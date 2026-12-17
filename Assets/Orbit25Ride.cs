using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Добавить на корень Orbit25. Игрок остаётся в своей иерархии.
// Геометрия траектории берётся из пяти точек внутри FBX.
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class Orbit25Ride : MonoBehaviour
{
    [Tooltip("Rigidbody скелета с компонентом SkeletonChairEmote.")]
    public Rigidbody player;
    [Tooltip("Камера следует за коляской и переворачивается вместе с ней.")]
    public bool followRide = true;
    [Tooltip("Если оставить пустым, используется Main Camera.")]
    public Camera rideCamera;
    [Tooltip("Перетащи сюда скрипт обзора мышью, если он также управляет камерой. На время заезда он будет приостановлен.")]
    public MonoBehaviour cameraController;
    [Tooltip("Расстояние за коляской вдоль дороги, в метрах.")]
    [Range(3.2f, 5.2f)] public float followDistance = 4.25f;
    [Tooltip("Высота камеры над дорогой, в метрах.")]
    [Range(1.7f, 2.9f)] public float followHeight = 2.15f;
    [Tooltip("Длительность перехода к камере заезда и обратно, в секундах.")]
    [Range(0.15f, 1f)] public float transitionTime = 0.55f;
    [Tooltip("Скрыть декоративные балки, накладки и болты на время заезда. Полотно и бортики останутся.")]
    public bool lightweight;
    [Tooltip("Предельная скорость в м/с при масштабе трассы 1.")]
    [Min(1f)] public float topSpeed = 26f;
    [Tooltip("Разгон при нажатии W в м/с².")]
    [Min(0.1f)] public float acceleration = 11f;
    [Tooltip("Торможение на S в м/с².")]
    [Min(0.1f)] public float braking = 22f;
    [Tooltip("Потеря скорости в секунду после отпускания газа.")]
    [Min(0.1f)] public float coasting = 5f;
    [Tooltip("Насколько быстро коляска уходит в сторону при нажатии A или D.")]
    [Min(0.1f)] public float steeringSpeed = 4.8f;
    [Tooltip("Создать MeshCollider на дороге и двух бортах при запуске.")]
    public bool buildColliders = true;
    public bool IsRiding { get; private set; }

    const int Steps = 240;
    const float Tau = Mathf.PI * 2f;
    public float Speed => IsRiding ? speed * scale : 0f;
    const float StartDistance = 31f;
    const float FinishDistance = 24f;
    readonly float[] arc = new float[Steps + 1];
    Vector3 grid, entry, exit, stop, up, forward, shift, right;
    float radius, scale;
    float distance, lane, speed, lateral, laneLimit;
    float previousAlong, previousLane, previousHeight;
    float cameraBlend, steeringAngle, nextSearch, entryHeight;
    bool routeReady, havePrevious, gas, brake;
    int steer;
    Rigidbody lastPlayer;
    Rigidbody body;
    Transform rearL, rearR, frontL, frontR, view;
    Vector3 originOffset, cameraOffset, returnOffset, lastEye;
    Quaternion axisCorrection, cameraOffsetRotation, returnRotation, lastLook;
    Transform returnTarget;
    MonoBehaviour pausedController;
    float cameraLane, returnTime;
    bool returning, externalView;
    readonly List<Transform> wheelParts = new List<Transform>(96);
    readonly List<Renderer> decoration = new List<Renderer>(5);
    readonly List<Renderer> hidden = new List<Renderer>(5);
    bool hadContacts;
    RigidbodyInterpolation oldInterpolation;
    CollisionDetectionMode oldDetection;

    void Start()
    {
        routeReady = ReadRoute();
        if (!routeReady)
            Debug.LogWarning("Orbit25 требует пять точек Orbit_ внутри FBX. Проверь корень, горизонтальность и равномерный масштаб трассы.", this);
    }

    Transform Child(string id)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == id) return t;
        return null;
    }

    void Awake()
    {
        foreach (string part in new[] { "Bolts", "Brackets", "Chassis", "Lattice", "Rails" })
        {
            Transform t = Child(part);
            Renderer r = t ? t.GetComponent<Renderer>() : null;
            if (r) decoration.Add(r);
        }
        if (!buildColliders) return;
        foreach (string part in new[] { "Road", "BarrierL", "BarrierR" })
        {
            Transform t = Child(part);
            MeshFilter filter = t ? t.GetComponent<MeshFilter>() : null;
            if (!filter || !filter.sharedMesh)
            {
                Debug.LogWarning("Orbit25 не нашёл " + part + ". Проверь корень модели.", this);
                continue;
            }
            if (!t.GetComponent<MeshCollider>())
                t.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
    }

    bool ReadRoute()
    {
        Transform a = Child("Orbit_Grid"), b = Child("Orbit_LoopIn"), c = Child("Orbit_LoopOut");
        Transform d = Child("Orbit_Stop"), e = Child("Orbit_Summit");
        if (!a || !b || !c || !d || !e) return false;
        grid = a.position;
        entry = b.position;
        exit = c.position;
        stop = d.position;
        Vector3 height = e.position - (entry + exit) * 0.5f;
        up = height.normalized;
        forward = (entry - grid).normalized;
        shift = exit - entry;
        radius = height.magnitude * 0.5f;
        scale = radius / 12.5f;
        if (scale < 0.01f || Vector3.Dot(up, Vector3.up) < 0.999f ||
            Mathf.Abs(shift.magnitude / scale - 9f) > 0.03f ||
            Mathf.Abs(Vector3.Distance(entry, grid) / scale - 35f) > 0.03f ||
            ((stop - exit) / scale - 32f * forward).magnitude > 0.03f ||
            Mathf.Abs(Vector3.Dot(shift.normalized, forward)) > 0.001f) return false;
        right = Vector3.Cross(up, forward).normalized;
        Vector3 last = entry;
        arc[0] = 0f;
        for (int i = 1; i <= Steps; i++)
        {
            Loop((float)i / Steps, out Vector3 p, out _, out _);
            arc[i] = arc[i - 1] + Vector3.Distance(last, p) / scale;
            last = p;
        }
        return true;
    }

    // Вертикальная окружность и плавное смещение между двумя прямыми.
    // Боковая скорость на обоих стыках равна нулю.
    void Loop(float u, out Vector3 p, out Vector3 tangent, out Vector3 normal)
    {
        float a = Tau * u, sn = Mathf.Sin(a), cs = Mathf.Cos(a);
        p = entry + shift * (u - sn / Tau) + radius * (forward * sn + up * (1f - cs));
        tangent = (shift * (1f - cs) + Tau * radius * (forward * cs + up * sn)).normalized;
        normal = up * cs - forward * sn;
    }

    // Расстояние вдоль трассы задаёт игрок. Ноль соответствует началу подъёма.
    void Sample(float s, out Vector3 p, out Vector3 tangent, out Vector3 normal)
    {
        tangent = forward;
        normal = up;
        if (s <= 0f) { p = entry + forward * (s * scale); return; }
        if (s >= arc[Steps]) { p = exit + forward * ((s - arc[Steps]) * scale); return; }
        int lo = 0, hi = Steps;
        while (hi > lo + 1)
        {
            int m = (lo + hi) / 2;
            if (arc[m] <= s) lo = m; else hi = m;
        }
        Loop((lo + Mathf.InverseLerp(arc[lo], arc[hi], s)) / Steps, out p, out tangent, out normal);
    }

    bool VisibleWheels => rearL && rearR && frontL && frontR &&
        rearL.gameObject.activeInHierarchy && rearR.gameObject.activeInHierarchy &&
        frontL.gameObject.activeInHierarchy && frontR.gameObject.activeInHierarchy;

    void FindWheels()
    {
        if (!player) return;
        rearL = rearR = frontL = frontR = null;
        player.GetComponentsInChildren<Transform>(true, wheelParts);
        foreach (Transform t in wheelParts)
        {
            if (t.name == "Rear_L") rearL = t;
            if (t.name == "Rear_R") rearR = t;
            if (t.name == "Caster_L") frontL = t;
            if (t.name == "Caster_R") frontR = t;
        }
    }

    void Update()
    {
        gas = brake = false;
        steer = 0;
        bool cancel = false;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            gas = k.wKey.isPressed || k.upArrowKey.isPressed;
            brake = k.sKey.isPressed || k.downArrowKey.isPressed;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) steer--;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) steer++;
            cancel = k.escapeKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        gas = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        brake = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer--;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer++;
        cancel = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.C);
#endif
        if (IsRiding)
        {
            if (cancel || !body || body != player || !VisibleWheels) EndRide(false);
            return;
        }
        if (!routeReady || !player || player.isKinematic || cancel || Time.timeScale <= 0f)
        {
            havePrevious = false;
            return;
        }
        if (lastPlayer != player || (!rearL && Time.time >= nextSearch))
        {
            lastPlayer = player;
            FindWheels();
            nextSearch = Time.time + 0.5f;
            havePrevious = false;
        }
        if (!VisibleWheels) { havePrevious = false; return; }
        CheckStart();
    }

    // Пересечение плоскости ворот в прямом направлении. Не зависит от частоты кадров
    // и не требует отдельного триггера. Соседняя финишная полоса исключена.
    void CheckStart()
    {
        Vector3 rear = (rearL.position + rearR.position) * 0.5f;
        Vector3 front = (frontL.position + frontR.position) * 0.5f;
        Vector3 wheelbase = Vector3.ProjectOnPlane(front - rear, up);
        float size = wheelbase.magnitude / 0.421f;
        if (size < 0.01f || Mathf.Abs(Vector3.Dot(front - rear, up) / size + 0.23625f) > 0.055f)
        {
            havePrevious = false;
            return;
        }
        Vector3 ground = rear + 0.475f * wheelbase - up * (0.315f * size);
        Vector3 rel = (ground - entry) / scale;
        float along = Vector3.Dot(rel, forward);
        float across = Vector3.Dot(rel, right);
        float height = Vector3.Dot(rel, up);
        bool crossed = havePrevious && previousAlong < -StartDistance && along >= -StartDistance;
        if (crossed && along <= 0f && Mathf.Abs(across) < 3.34f && Mathf.Abs(height) < 0.24f &&
            Mathf.Abs(Velocity(player).y) < 1f)
        {
            float t = Mathf.InverseLerp(previousAlong, along, -StartDistance);
            float gateX = Mathf.Lerp(previousLane, across, t);
            float gateY = Mathf.Lerp(previousHeight, height, t);
            if (Mathf.Abs(gateX) < 3.34f && Mathf.Abs(gateY) < 0.24f)
            {
                distance = along;
                laneLimit = Mathf.Max(0f, 3.34f - 0.62f * size / scale);
                lane = across;
                entryHeight = height;
                BeginRide(ground, wheelbase);
                return;
            }
        }
        previousAlong = along;
        previousLane = across;
        previousHeight = height;
        havePrevious = true;
    }

    void BeginRide(Vector3 ground, Vector3 wheelbase)
    {
        havePrevious = false;
        body = player;
        Vector3 incoming = Velocity(body) / scale;
        speed = Mathf.Min(Mathf.Max(1f, topSpeed), Vector3.ProjectOnPlane(incoming, up).magnitude);
        lateral = Mathf.Clamp(Vector3.Dot(incoming, right), -steeringSpeed, steeringSpeed);
        steeringAngle = Vector3.SignedAngle(forward, wheelbase, up);
        cameraBlend = 0f;
        cameraLane = lane;
        returning = false;
        returnTarget = null;
        if (lightweight)
        {
            foreach (Renderer r in decoration)
                if (r && !r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }
        Quaternion originalRotation = body.transform.rotation;
        Vector3 originalPosition = body.transform.position;
        Quaternion inv = Quaternion.Inverse(Quaternion.LookRotation(wheelbase.normalized, up));
        axisCorrection = inv * originalRotation;
        originOffset = inv * (originalPosition - ground);
        hadContacts = body.detectCollisions;
        oldInterpolation = body.interpolation;
        oldDetection = body.collisionDetectionMode;
        Camera cam = rideCamera ? rideCamera : Camera.main;
        view = followRide && cam ? cam.transform : null;
        if (view == body.transform || (view && body.transform.IsChildOf(view))) view = null;
        if (view)
        {
            cameraOffset = view.position - originalPosition;
            cameraOffsetRotation = view.rotation;
            lastEye = view.position;
            lastLook = view.rotation;
            if (cameraController && cameraController != this && cameraController.isActiveAndEnabled)
            {
                pausedController = cameraController;
                pausedController.enabled = false;
            }
        }
        IsRiding = true;
        StopMotion(body);
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.detectCollisions = false;
        body.isKinematic = true;
    }

    // Независимые от FPS шаги. Без газа коляска замедляется и остаётся на месте
    // даже на вершине петли. Управление относительно полотна сохраняется при перевороте.
    void Drive(float dt)
    {
        Sample(distance, out _, out Vector3 tangent, out _);
        float slope = Vector3.Dot(tangent, up);
        float old = speed;
        if (brake || !gas)
            speed = Mathf.MoveTowards(speed, 0f, Mathf.Max(0.1f, brake ? braking : coasting) * dt);
        else
        {
            float power = Mathf.Max(0.1f, acceleration);
            float target = Mathf.Max(1f, topSpeed) * (1f - 0.35f * Mathf.Max(0f, slope));
            speed = Mathf.MoveTowards(speed, target, power * (1f - 0.4f * slope) * dt);
        }
        float travel = (old + speed) * 0.5f;
        float maxSide = Mathf.Min(Mathf.Max(0.1f, steeringSpeed), travel * 0.52f);
        lateral = Mathf.MoveTowards(lateral, steer * maxSide, 21f * dt);
        lateral = Mathf.Clamp(lateral, -maxSide, maxSide);
        float before = lane;
        // Если въехали вплотную к бортику, возвращаемся в безопасную полосу плавно.
        float bound = Mathf.Max(laneLimit, Mathf.Abs(lane) - travel * dt * 0.52f);
        lane = Mathf.Clamp(lane + lateral * dt, -bound, bound);
        lateral = (lane - before) / dt;
        float ahead = Mathf.Sqrt(Mathf.Max(0f, travel * travel - lateral * lateral));
        distance = Mathf.Min(distance + ahead * dt, arc[Steps] + FinishDistance);
        // Не поворачиваем коляску рывком при остановке и контакте с краем.
        float desired = Mathf.Atan2(lateral, Mathf.Max(ahead, 1.4f)) * Mathf.Rad2Deg;
        float turn = Mathf.Min(180f, 12f * Mathf.Abs(Mathf.DeltaAngle(steeringAngle, desired)));
        steeringAngle = Mathf.MoveTowardsAngle(steeringAngle, desired, turn * dt);
        cameraLane += (lane - cameraLane) * (1f - Mathf.Exp(-10f * dt));
    }

    void LateUpdate()
    {
        if (returning) { ReturnView(); return; }
        if (!IsRiding || !body) return;
        float frame = Mathf.Min(Time.deltaTime, 0.25f);
        if (frame > 0f)
        {
            int ticks = Mathf.CeilToInt(frame * 120f);
            for (int i = 0; i < ticks; i++) Drive(frame / ticks);
            cameraBlend = Mathf.Min(1f, cameraBlend + frame / Mathf.Max(0.15f, transitionTime));
        }
        SetPose();
        if (distance >= arc[Steps] + FinishDistance) EndRide(true);
    }

    void SetPose()
    {
        Sample(distance, out Vector3 p, out Vector3 tangent, out Vector3 normal);
        Vector3 side = Vector3.Cross(normal, tangent).normalized;
        float blend = Mathf.SmoothStep(0f, 1f, cameraBlend);
        p += side * (lane * scale) + normal * (entryHeight * scale * (1f - blend));
        Quaternion q = Quaternion.AngleAxis(steeringAngle, normal) * Quaternion.LookRotation(tangent, normal);
        Vector3 root = p + q * originOffset;
        // На время проезда тело кинематическое, столкновения отключены.
        // Модель и камера получают позы одного кадра, без ожидания следующего шага физики.
        body.transform.SetPositionAndRotation(root, q * axisCorrection);
        if (!view) return;

        // Точка на дороге позади игрока проходит поворот вслед за коляской.
        // Сглаживаем только поперечное смещение, чтобы не отстать на высокой скорости.
        float gap = Mathf.Clamp(followDistance, 3.2f, 5.2f);
        float height = Mathf.Clamp(followHeight, 1.7f, 2.9f);
        Sample(distance - gap, out Vector3 behind, out Vector3 aft, out Vector3 aftUp);
        Vector3 eye = behind + scale * (aftUp * height + Vector3.Cross(aftUp, aft) * cameraLane);
        Vector3 focus = p + normal * (0.78f * scale);
        // Коляска в нижней части кадра, верх кадра свободен для обзора трассы.
        Quaternion look = Quaternion.LookRotation(focus - eye, normal)
                          * Quaternion.AngleAxis(-7f, Vector3.right);
        if (blend < 1f)
        {
            eye = OrbitBlend(focus, root + cameraOffset, eye, blend);
            look = Quaternion.Slerp(cameraOffsetRotation, look, blend);
        }
        SetView(eye, look);
    }

    // Дуга вокруг цели не проходит сквозь персонажа при смене ракурса.
    static Vector3 OrbitBlend(Vector3 center, Vector3 from, Vector3 to, float t)
    {
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        return center + Vector3.Slerp(from - center, to - center, t);
    }

    void SetView(Vector3 eye, Quaternion look)
    {
        view.SetPositionAndRotation(eye, look);
        lastEye = eye;
        lastLook = look;
    }

    void ResumeController()
    {
        if (pausedController) pausedController.enabled = true;
        pausedController = null;
    }

    void ReturnView()
    {
        if (!view || !returnTarget) { ClearView(); return; }
        returnTime += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, returnTime / Mathf.Max(transitionTime, 0.15f));
        Vector3 root = returnTarget.position;
        // Если сторонний скрипт уже задаёт вид, возвращаемся к его текущему ракурсу.
        externalView |= (view.position - lastEye).sqrMagnitude > 0.000001f ||
                        Mathf.Abs(Quaternion.Dot(view.rotation, lastLook)) < 0.999999f;
        Vector3 goal = externalView ? view.position : root + cameraOffset;
        Quaternion angle = externalView ? view.rotation : cameraOffsetRotation;
        SetView(OrbitBlend(root, root + returnOffset, goal, t),
            Quaternion.Slerp(returnRotation, angle, t));
        if (t >= 1f) ClearView();
    }

    void ClearView()
    {
        returning = false;
        view = null;
        returnTarget = null;
    }

    static Vector3 Velocity(Rigidbody rb)
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    static void StopMotion(Rigidbody rb)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = Vector3.zero;
#else
        rb.velocity = Vector3.zero;
#endif
        rb.angularVelocity = Vector3.zero;
    }

    public void CancelRide() => EndRide(false);

    void EndRide(bool finished)
    {
        if (!IsRiding) return;
        IsRiding = false;
        havePrevious = false;
        foreach (Renderer r in hidden) if (r) r.forceRenderingOff = false;
        hidden.Clear();
        if (!body)
        {
            ResumeController();
            ClearView();
            return;
        }
        // Перед возвращением физике явно передаём последнюю видимую позу.
        Vector3 root = body.transform.position;
        Quaternion rotation = finished ? body.transform.rotation : Quaternion.LookRotation(forward, up) * axisCorrection;
        body.position = root;
        body.rotation = rotation;
        body.transform.SetPositionAndRotation(root, rotation);
        if (view)
        {
            returnTarget = body.transform;
            returnOffset = lastEye - root;
            returnRotation = lastLook;
            returnTime = 0f;
            externalView = false;
            returning = true;
            SetView(lastEye, lastLook);
        }
        body.isKinematic = false;
        body.detectCollisions = hadContacts;
        body.collisionDetectionMode = oldDetection;
        body.interpolation = oldInterpolation;
        StopMotion(body);
        body.WakeUp();
        body = null;
        ResumeController();
    }

    void OnDisable()
    {
        havePrevious = false;
        EndRide(false);
        if (returning && view && returnTarget)
            view.SetPositionAndRotation(returnTarget.position + cameraOffset, cameraOffsetRotation);
        ResumeController();
        ClearView();
    }
}
