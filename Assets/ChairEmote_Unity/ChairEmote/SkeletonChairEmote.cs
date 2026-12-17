using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// На тот же объект, где у обычного скелета находятся Animator и SkeletonMovement.
// При входе сохраняем контроллер. Пока активна эмоция, позой управляют четыре клипа.
[DefaultExecutionOrder(-120)]
[DisallowMultipleComponent, RequireComponent(typeof(Animator))]
public class SkeletonChairEmote : MonoBehaviour
{
#if ENABLE_INPUT_SYSTEM
    public Key toggleKey = Key.C;
#else
    public KeyCode toggleKey = KeyCode.C;
#endif
    [Tooltip("Отключи, если нужна только эмоция на месте.")]
    public bool allowRide = true;
    [Tooltip("По умолчанию WASD задаёт направление по осям мира. Включи для управления относительно камеры.")]
    public bool cameraRelative = false;
    [Tooltip("Используется только при включённом Camera Relative. Если поле пустое, берём Main Camera.")]
    public Transform cameraTransform;
    [Tooltip("Прыжок на пробел, когда скелет уже сидит.")]
    public bool allowJump = true;
    [Tooltip("Приблизительная высота в метрах при обычной гравитации без демпфирования.")]
    [Min(0f)] public float jumpHeight = 0.8f;
    [Tooltip("Максимальный подъём передних колёс в градусах.")]
    [Min(0f)] public float jumpTilt = 17f;
    [Tooltip("Сальто назад вместе с коляской на Q. Для него нужен включённый Allow Jump.")]
    public bool allowBackflip = true;
    [Tooltip("Высота прыжка с сальто в метрах. На обычный прыжок не влияет.")]
    [Min(0f)] public float backflipHeight = 1.35f;
    [Tooltip("Базовая скорость в метрах в секунду.")]
    [Min(0f)] public float speed = 0.99f;
    [Tooltip("Скорость поворота в градусах в секунду.")]
    [Min(0f)] public float turnSpeed = 540f;
    [Tooltip("Время разгона от нуля до Speed в секундах. При нуле старт мгновенный.")]
    [Min(0f)] public float accelerationTime = 0.2f;
    [Tooltip("Время до остановки после отпускания клавиш движения в секундах. Ноль для мгновенной остановки.")]
    [Min(0f)] public float brakeTime = 0.2f;
    [Tooltip("После достижения Speed продолжать разгон на столько м/с за секунду, пока есть ввод движения. Ноль оставляет постоянную скорость.")]
    [Min(0f)] public float extraAcceleration = 0f;
    [Tooltip("Частота толчков руками при быстрой езде, в секунду. Ноль привязывает их к оборотам даже на большой скорости.")]
    [Min(0f)] public float maxPushRate = 1.8f;
    [Tooltip("Имя обычного состояния покоя на базовом слое.")]
    public string idleState = "Idle";
    [Tooltip("Другие скрипты, которые нужно отключить на время эмоции. Скрипты SkeletonMovement и JingleBonesDance находятся автоматически.")]
    public MonoBehaviour[] pauseAlso;

    private enum Phase { Walking, SittingDown, Seated, GettingUp }
    private Phase phase;
    private enum Hop { None, Windup, Air, Landing }
    private Hop hop;
    private const float WindupDuration = 0.12f;
    private const float LandingDuration = 0.28f;
    private readonly HashSet<Collider> supports = new HashSet<Collider>();
    private float hopTime, flightDuration, landingPitch, landingGrip;
    private bool jumpRequested;
    private bool backflip;
    private float HopHeight => backflip ? backflipHeight : jumpHeight;
    private Quaternion rootNeutral;
    public bool IsJumping => hop != Hop.None;
    public bool IsActive => phase != Phase.Walking;

    private const float RootHeight = 0.98016146f;
    private const float ThighLength = 0.45457317f;
    private const float Radius = 0.315f;
    private const string Folder = "BonesChair/";
    private readonly string[] clipNames = { "ChairSit", "ChairIdle", "ChairRoll", "ChairRise" };
    private readonly string[] wheelNames = { "Rear_L", "Rear_R", "Caster_L", "Caster_R" };
    private readonly AnimationClip[] clips = new AnimationClip[4];
    private readonly AnimationClipPlayable[] players = new AnimationClipPlayable[5];
    private readonly Transform[] wheels = new Transform[4];
    private readonly Quaternion[] wheelRest = new Quaternion[4];
    private readonly float[] angles = new float[4];
    private readonly List<MonoBehaviour> paused = new List<MonoBehaviour>();
    private Animator anim;
    private Rigidbody body;
    private Transform pivot, thigh, otherThigh, calf, ankle, toe, otherAnkle, otherToe, chair;
    private RuntimeAnimatorController savedController;
    private AnimatorCullingMode savedCulling;
    private bool savedRootMotion;
    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private Vector3 pivotLocal, floorLocal, lastPosition;
    private Quaternion heading, propCorrection;
    private float scale, propScale, clock, stillTime, rollTime, rideMix, velocity;
    private Vector2 moveInput;
    private Vector3 travelDirection;
    private Camera mainCamera;
    private const RigidbodyConstraints RideAxes = RigidbodyConstraints.FreezePositionX
        | RigidbodyConstraints.FreezePositionZ;
    private bool addedYawLock;
    private RigidbodyConstraints releasedAxes;
    private bool exitQueued;
    private float brakeStart;
#if UNITY_2022_3_OR_NEWER
    private float previousVelocityLimit;
    private bool raisedVelocityLimit;
#endif
    private int idleHash;

    private static Transform Find(Transform parent, string target)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == target) return t;
        return null;
    }

    private void Awake()
    {
        anim = GetComponent<Animator>();
        body = GetComponent<Rigidbody>();
        pivot = Find(transform, "Bip01");
        thigh = Find(transform, "Bip01_L_Thigh");
        otherThigh = Find(transform, "Bip01_R_Thigh");
        calf = Find(transform, "Bip01_L_Calf");
        ankle = Find(transform, "Bip01_L_Foot");
        toe = Find(transform, "Bip01_L_Toe0");
        otherAnkle = Find(transform, "Bip01_R_Foot");
        otherToe = Find(transform, "Bip01_R_Toe0");
        if (!pivot || pivot == transform || !thigh || !otherThigh || !calf || !ankle || !toe || !otherAnkle || !otherToe || anim.isHuman)
        {
            Fail("Поставь компонент на корень обычного скелета с Animator. Нужен исходный риг Bip01, Generic, без Optimize Game Objects.");
            return;
        }
        foreach (var clip in Resources.LoadAll<AnimationClip>(Folder + "BonesChairMoves"))
        {
            if (clip.name.StartsWith("__preview__")) continue;
            for (int i = 0; i < clips.Length; i++)
                if (clip.name.EndsWith(clipNames[i])) clips[i] = clip;
        }
        for (int i = 0; i < clips.Length; i++)
            if (!clips[i] || clips[i].length <= 0f || clips[i].legacy)
            {
                Fail("Не найден Generic-клип " + clipNames[i] + ". Проверь папку Resources/BonesChair и Import Animation.");
                return;
            }
        var prefab = Resources.Load<GameObject>(Folder + "BonesChairProp");
        if (!prefab) { Fail("В Resources/BonesChair нет BonesChairProp. Скопируй папку ChairEmote целиком."); return; }
        chair = Instantiate(prefab, transform, false).transform;
        chair.localScale = Vector3.one;
        chair.localRotation = Quaternion.identity;
        chair.localPosition = Vector3.zero;
        chair.gameObject.SetActive(false);
        for (int i = 0; i < 4; i++)
        {
            wheels[i] = Find(chair, wheelNames[i]);
            if (!wheels[i]) { Fail("В коляске не найдено колесо " + wheelNames[i]); return; }
            wheelRest[i] = wheels[i].localRotation;
        }
        Vector3 wheelbase = chair.InverseTransformPoint(wheels[2].position) - chair.InverseTransformPoint(wheels[0].position)
                          + chair.InverseTransformPoint(wheels[3].position) - chair.InverseTransformPoint(wheels[1].position);
        wheelbase.y = 0f;
        if (wheelbase.sqrMagnitude < 0.000001f) { Fail("Проверь импорт колёс BonesChairProp."); return; }
        propScale = 0.842f / wheelbase.magnitude;
        propCorrection = Quaternion.Inverse(Quaternion.LookRotation(wheelbase));
    }

    private void Fail(string message)
    {
        Debug.LogError("[SkeletonChairEmote] " + message, this);
        enabled = false;
    }

    private void Update()
    {
        bool press = false, space = false, flip = false;
        moveInput = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            space = k.spaceKey.wasPressedThisFrame;
            flip = k.qKey.wasPressedThisFrame;
            press = toggleKey != Key.None && k[toggleKey].wasPressedThisFrame;
            if (k.wKey.isPressed || k.upArrowKey.isPressed)    moveInput.y += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed)  moveInput.y -= 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed)  moveInput.x -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) moveInput.x += 1f;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        space = Input.GetKeyDown(KeyCode.Space);
        flip = Input.GetKeyDown(KeyCode.Q);
        press = Input.GetKeyDown(toggleKey);
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    moveInput.y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  moveInput.y -= 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  moveInput.x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveInput.x += 1f;
#endif
        if (Time.deltaTime <= 0f) return;
        if (press) ToggleChair();
        else if (flip && allowBackflip) BackflipChair();
        else if (space) JumpChair();
        if (!IsActive) return;
        float dt = Time.deltaTime;
        clock += dt;
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        delta.y = 0f;
        if (phase == Phase.SittingDown && clock >= clips[0].length)
        {
            phase = Phase.Seated;
            clock = 0f;
        }
        if (phase == Phase.Seated)
        {
            // Учитываем реальный пройденный путь и во время разворота на 90 или 180 градусов.
            float travel = delta.magnitude;
            float meters = travel / Mathf.Max(0.00001f, scale * Mathf.Abs(transform.lossyScale.y));
            // Ободы проходят фактическое расстояние. Для рук можно отдельно задать темп.
            float strokeDelta = meters * clips[2].length / (2f * Mathf.PI * Radius);
            if (maxPushRate > 0f) strokeDelta = Mathf.Min(strokeDelta, maxPushRate * dt * clips[2].length * 0.5f);
            rollTime = Mathf.Repeat(rollTime + strokeDelta, clips[2].length);
            stillTime = Mathf.Repeat(stillTime + dt, clips[1].length);
            float target = velocity > 0.02f && !exitQueued && allowRide ? 1f : 0f;
            rideMix = Mathf.MoveTowards(rideMix, target, 4.5f * dt);
            for (int i = 0; i < 4; i++)
                angles[i] = Mathf.Repeat(angles[i] + meters * Mathf.Rad2Deg / (i < 2 ? Radius : Radius * 0.25f), 360f);
            if (exitQueued && !IsJumping && rideMix <= 0f && velocity <= 0.001f)
            {
                phase = Phase.GettingUp;
                clock = 0f;
            }
        }
        if (phase == Phase.GettingUp && clock >= clips[3].length) { Finish(); return; }
        ShowPose();
    }

    // Можно вызывать и из события Button.onClick.
    public void ToggleChair()
    {
        if (!isActiveAndEnabled) return;
        if (IsActive)
        {
            exitQueued = true;
            jumpRequested = false;
            if (hop == Hop.Windup) ClearHop();
            return;
        }
        if (!anim.isActiveAndEnabled || !anim.runtimeAnimatorController || anim.layerCount == 0)
        {
            Debug.LogWarning("Для эмоции нужен активный Animator с обычным контроллером скелета.", this);
            return;
        }
        idleHash = Animator.StringToHash(anim.GetLayerName(0) + "." + idleState);
        if (!anim.HasState(0, idleHash))
        {
            Debug.LogWarning("В поле Idle State укажи имя обычного состояния покоя из Animator.", this);
            return;
        }
        if (anim.IsInTransition(0) || anim.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash) return;
        if (body && !body.isKinematic && Mathf.Abs(BodyVelocity.y) > 0.2f) return;

        savedController = anim.runtimeAnimatorController;
        savedRootMotion = anim.applyRootMotion;
        savedCulling = anim.cullingMode;
        pivotLocal = pivot.localPosition;
        ClearHop();
        brakeStart = 0f;
#if UNITY_2022_3_OR_NEWER
        raisedVelocityLimit = false;
        if (body) previousVelocityLimit = body.maxLinearVelocity;
#endif
        if (body && !body.isKinematic) body.WakeUp();
        phase = Phase.SittingDown;
        exitQueued = false;
        clock = stillTime = rollTime = rideMix = velocity = 0f;
        travelDirection = Vector3.zero;
        mainCamera = null;
        lastPosition = transform.position;
        for (int i = 0; i < 4; i++) angles[i] = 0f;
        try
        {
            LockChairYaw();
            foreach (var script in GetComponents<MonoBehaviour>())
                if (script && (script.GetType().Name == "SkeletonMovement" || script.GetType().Name == "JingleBonesDance"))
                    Pause(script);
            if (pauseAlso != null) foreach (var script in pauseAlso) Pause(script);

            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.runtimeAnimatorController = null;
            graph = PlayableGraph.Create("Skeleton chair emote");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Bip01", anim);
            // Дополнительный вход берёт из ChairRoll только те позы, где обе кисти на ободах.
            mixer = AnimationMixerPlayable.Create(graph, players.Length);
            for (int i = 0; i < players.Length; i++)
            {
                players[i] = AnimationClipPlayable.Create(graph, clips[i == 4 ? 2 : i]);
                graph.Connect(players[i], 0, mixer, i);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            mixer.SetInputWeight(0, 1f);
            graph.Evaluate(0f);
            pivot.localPosition = pivotLocal;
            rootNeutral = pivot.localRotation;
            // У исходного и исправленного FBX разная высота Bip01. Используем высоту игрока до нажатия C.
            scale = Vector3.Distance(transform.InverseTransformPoint(thigh.position), transform.InverseTransformPoint(calf.position)) / ThighLength;
            Vector3 face = transform.InverseTransformDirection((toe.position - ankle.position) + (otherToe.position - otherAnkle.position));
            Vector3 across = transform.InverseTransformDirection(otherThigh.position - thigh.position);
            Vector3 straight = Vector3.Cross(across, Vector3.up);
            if (Vector3.Dot(straight, face) < 0f) straight = straight * -1f;
            heading = straight.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(straight) : Quaternion.identity;
            floorLocal = transform.InverseTransformPoint(pivot.position) - Vector3.up * (RootHeight * scale);
            floorLocal += heading * (new Vector3(-0.000121f, 0f, -0.005336f) * scale);
            ShowPose();
        }
        catch { Finish(); throw; }
    }

    private void Pause(MonoBehaviour script)
    {
        if (!script || script == this || !script.enabled) return;
        paused.Add(script);
        script.enabled = false;
    }

    // Не даём столкновениям раскручивать коляску вокруг вертикальной оси.
    private void LockChairYaw()
    {
        if (!body || body.isKinematic || (body.constraints & RigidbodyConstraints.FreezeRotationY) != 0) return;
        Vector3 spin = body.angularVelocity;
        spin.y = 0f;
        body.angularVelocity = spin;
        body.constraints |= RigidbodyConstraints.FreezeRotationY;
        addedYawLock = true;
    }

    private void RestoreChairYaw()
    {
        if (addedYawLock && body) body.constraints &= ~RigidbodyConstraints.FreezeRotationY;
        addedYawLock = false;
    }

    // Для езды освобождаем только перемещение по X и Z.
    private void SetRideAxes(bool riding)
    {
        if (riding && body && !body.isKinematic)
        {
            RigidbodyConstraints blocked = body.constraints & RideAxes;
            if (blocked == RigidbodyConstraints.None) return;
            releasedAxes |= blocked;
            body.constraints &= ~blocked;
            body.WakeUp();
        }
        else if (releasedAxes != RigidbodyConstraints.None)
        {
            if (body) body.constraints |= releasedAxes;
            releasedAxes = RigidbodyConstraints.None;
        }
    }

    private Vector3 GetMoveDirection()
    {
        // Поворот скелета или камеры не меняет курс при удержании клавиш.
        if (!cameraRelative)
            return new Vector3(moveInput.x, 0f, moveInput.y).normalized;

        Transform view = cameraTransform;
        if (!view)
        {
            if (!mainCamera || !mainCamera.isActiveAndEnabled) mainCamera = Camera.main;
            if (mainCamera) view = mainCamera.transform;
        }
        Vector3 flatForward = view ? view.forward : Vector3.forward;
        flatForward.y = 0f;
        // Для камеры прямо над персонажем восстанавливаем направление через её правую ось.
        if (flatForward.sqrMagnitude < 0.000001f && view)
            flatForward = Vector3.Cross(view.right, Vector3.up);
        if (flatForward.sqrMagnitude < 0.000001f) flatForward = Vector3.forward;
        flatForward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, flatForward);
        return (flatForward * moveInput.y + right * moveInput.x).normalized;
    }

    private Vector3 BodyVelocity
    {
        get
        {
#if UNITY_6000_0_OR_NEWER
            return body.linearVelocity;
#else
            return body.velocity;
#endif
        }
    }

    // Эти методы можно привязать к отдельным кнопкам в UI.
    public void JumpChair() => RequestHop(false);
    public void BackflipChair() => RequestHop(true);

    private void RequestHop(bool flip)
    {
        if (!isActiveAndEnabled || !allowJump || phase != Phase.Seated || IsJumping || jumpRequested || exitQueued) return;
        if (flip ? !allowBackflip || backflipHeight <= 0f : jumpHeight <= 0f) return;
        if (!CanLift())
        {
            Debug.LogWarning("Для прыжка нужен динамический Rigidbody с гравитацией и свободной осью Y в Freeze Position.", this);
            return;
        }
        body.WakeUp();
        backflip = flip;
        jumpRequested = true;
    }

    private bool CanLift()
    {
        return body && !body.isKinematic && body.useGravity && Physics.gravity.y < -0.01f
            && (body.constraints & RigidbodyConstraints.FreezePositionY) == 0;
    }

    // Проверяем направление контакта. Боковая стена и потолок не дают новый прыжок.
    private void TrackFloor(Collision hit)
    {
        if (!isActiveAndEnabled) return;
        for (int i = 0; i < hit.contactCount; i++)
        {
            if (hit.GetContact(i).normal.y >= 0.55f)
            {
                supports.Add(hit.collider);
                return;
            }
        }
        supports.Remove(hit.collider);
    }

    private void OnCollisionEnter(Collision hit) => TrackFloor(hit);
    private void OnCollisionStay(Collision hit) => TrackFloor(hit);
    private void OnCollisionExit(Collision hit) => supports.Remove(hit.collider);

    private bool Supported()
    {
        foreach (Collider surface in supports)
            if (surface && surface.enabled && surface.gameObject.activeInHierarchy && !surface.isTrigger) return true;
        return false;
    }

    private void ClearHop()
    {
        hop = Hop.None;
        jumpRequested = false;
        backflip = false;
        hopTime = 0f;
    }

    // Истинный полёт задаёт физика. Таймер нужен для позы и наклона.
    private void PhysicsHop(float dt)
    {
        if (!CanLift() || phase != Phase.Seated) { ClearHop(); return; }
        if (jumpRequested)
        {
            jumpRequested = false;
            if (!exitQueued && allowJump && hop == Hop.None && Supported() && BodyVelocity.y <= 0.35f)
            {
                hop = Hop.Windup;
                hopTime = 0f;
            }
            else backflip = false;
        }
        if (hop == Hop.None) return;
        hopTime += dt;
        if (hop == Hop.Windup)
        {
            if (!Supported() || exitQueued || !allowJump || HopHeight <= 0f || (backflip && !allowBackflip))
            {
                ClearHop();
                return;
            }
            if (hopTime + 0.00001f < WindupDuration) return;
            float gravity = -Physics.gravity.y;
            float upward = Mathf.Sqrt(2f * gravity) * Mathf.Sqrt(HopHeight);
            flightDuration = 2f * upward / gravity;
            float boost = upward + 0.5f * gravity * dt - BodyVelocity.y;
            RaiseLimitIfNeeded(BodyVelocity.magnitude + Mathf.Abs(boost));
            body.AddForce(Vector3.up * boost, ForceMode.VelocityChange);
            supports.Clear();
            hop = Hop.Air;
            hopTime = 0f;
        }
        else if (hop == Hop.Air)
        {
            if (Supported() && BodyVelocity.y <= 0.35f)
            {
                HopPose(out _, out landingGrip, out landingPitch);
                hop = Hop.Landing;
                hopTime = 0f;
            }
        }
        else if (hopTime >= LandingDuration) ClearHop();
    }

    private void HopPose(out float weight, out float grip, out float pitch)
    {
        weight = grip = pitch = 0f;
        if (hop == Hop.Windup)
        {
            weight = Ease(0f, WindupDuration, hopTime);
            grip = Mathf.Lerp(0.16f, 0.30f, weight);
            pitch = 0.25f * jumpTilt * weight;
        }
        else if (hop == Hop.Air)
        {
            float t = Mathf.Clamp01(hopTime / flightDuration);
            weight = 1f;
            grip = 0.30f - 0.19f * Ease(0f, 0.38f, t) + 0.08f * Ease(0.54f, 0.98f, t);
            pitch = backflip
                ? 0.25f * jumpTilt * (1f - Ease(0f, 0.25f, t))
                : jumpTilt * (0.25f + 0.75f * Ease(0f, 0.33f, t)) * (1f - Ease(0.39f, 0.96f, t));
        }
        else if (hop == Hop.Landing)
        {
            weight = 1f - Ease(0.08f, LandingDuration, hopTime);
            grip = Mathf.Lerp(landingGrip, 0.32f, Ease(0f, 0.085f, hopTime)) - 0.13f * Ease(0.085f, LandingDuration, hopTime);
            pitch = landingPitch * (1f - Ease(0f, 0.10f, hopTime));
        }
    }

    private void RaiseLimitIfNeeded(float requested)
    {
#if UNITY_2022_3_OR_NEWER
        // Увеличиваем предел только на этом Rigidbody и только на время поездки.
        if (requested > 0f && requested >= body.maxLinearVelocity)
        {
            float limit = requested * 1.25f + 1f;
            if (float.IsInfinity(limit) || float.IsNaN(limit)) return;
            body.maxLinearVelocity = limit;
            raisedVelocityLimit = true;
        }
#endif
    }

    private void AdvanceSpeed(bool drive, float dt)
    {
        if (exitQueued)
        {
            // На C после приземления останавливаемся даже при долгом торможении.
            brakeStart = velocity = 0f;
            return;
        }

        if (!drive)
        {
            if (brakeStart <= 0f) brakeStart = velocity;
            velocity = brakeTime <= 0f ? 0f :
                Mathf.MoveTowards(velocity, 0f, brakeStart * (dt / brakeTime));
            if (velocity <= 0.0001f) brakeStart = velocity = 0f;
            return;
        }

        brakeStart = 0f;
        float targetSpeed = Mathf.Max(0f, speed);
        if (velocity < targetSpeed)
        {
            velocity = accelerationTime <= 0f ? targetSpeed :
                Mathf.MoveTowards(velocity, targetSpeed, targetSpeed * (dt / accelerationTime));
        }
        else if (extraAcceleration > 0f)
        {
            // При движении скорость продолжает расти после разгона до Speed.
            float next = velocity + extraAcceleration * dt;
            if (!float.IsNaN(next) && !float.IsInfinity(next)) velocity = next;
        }
        else
        {
            velocity = targetSpeed;
        }
    }

    private void FixedUpdate()
    {
        if (!IsActive) return;
        SetRideAxes(allowRide && phase == Phase.Seated);
        if (!body || body.isKinematic) { ClearHop(); velocity = 0f; return; }
        float dt = Time.fixedDeltaTime;
        PhysicsHop(dt);
        // В воздухе сохраняем горизонтальную скорость и реакцию на препятствия.
        if (hop == Hop.Air) return;
        bool drive = allowRide && moveInput.sqrMagnitude > 0f && !exitQueued && phase == Phase.Seated;
        if (drive) travelDirection = GetMoveDirection();
        AdvanceSpeed(drive, dt);
        RaiseLimitIfNeeded(velocity + Mathf.Abs(BodyVelocity.y));

        // Скорость сразу направлена по вводу. Визуальный разворот не меняет траекторию.
        // Когда клавиши отпущены, тормозим вдоль последнего направления.
        if (velocity > 0.001f && turnSpeed > 0f && travelDirection.sqrMagnitude > 0f)
        {
            Quaternion target = Quaternion.LookRotation(travelDirection) * Quaternion.Inverse(heading);
            // Задаём ориентацию напрямую, не снимая Freeze Rotation Y и не создавая момента вращения.
            body.rotation = Quaternion.RotateTowards(body.rotation, target, turnSpeed * dt);
        }
        Vector3 current = BodyVelocity;
        current.y = 0f;
        Vector3 wanted = travelDirection * velocity;
        body.AddForce(wanted - current, ForceMode.VelocityChange);
    }

    private static float Ease(float from, float to, float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    }

    private float BackflipAngle()
    {
        if (!backflip || hop != Hop.Air || flightDuration <= 0f) return 0f;
        // Между шагами физики плавно доворачиваем модель. К касанию земли колёса уже внизу.
        float elapsed = hopTime + Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
        return 360f * Ease(0f, 0.93f * flightDuration, elapsed);
    }

    private void ShowPose()
    {
        float sit = phase == Phase.SittingDown ? 1f : 0f;
        float rise = phase == Phase.GettingUp ? Ease(0f, 0.12f, clock) : 0f;
        HopPose(out float brace, out float grip, out float pitch);
        float roll = Mathf.SmoothStep(0f, 1f, rideMix);
        mixer.SetInputWeight(0, sit);
        mixer.SetInputWeight(1, (1f - sit - rise) * (1f - roll) * (1f - brace));
        mixer.SetInputWeight(2, (1f - sit - rise) * roll * (1f - brace));
        mixer.SetInputWeight(3, rise);
        mixer.SetInputWeight(4, brace);
        players[4].SetTime(grip);
        players[0].SetTime(phase == Phase.SittingDown ? clock : 0f);
        players[1].SetTime(stillTime);
        players[2].SetTime(rollTime);
        players[3].SetTime(phase == Phase.GettingUp ? clock : 0f);
        pivot.localRotation = rootNeutral;
        graph.Evaluate(0f);
        pivot.localPosition = pivotLocal;

        float time = phase == Phase.SittingDown ? clock : phase == Phase.GettingUp ? clips[3].length - clock : clips[0].length;
        float size = Ease(0.41f, 0.94f, time);
        bool show = size > 0.002f;
        if (chair.gameObject.activeSelf != show) chair.gameObject.SetActive(show);
        if (!show) return;
        float back = 0.20f + 0.62f * (1f - Ease(0.40f, 0.96f, time));
        chair.localRotation = heading * propCorrection;
        chair.localPosition = floorLocal - heading * Vector3.forward * (back * scale);
        chair.localScale = Vector3.one * (size * scale * propScale);
        Vector3 axis = chair.InverseTransformDirection(transform.rotation * heading * Vector3.right);
        for (int i = 0; i < 4; i++)
            wheels[i].localRotation = Quaternion.AngleAxis(angles[i], axis) * wheelRest[i];

        if (pitch > 0.001f)
        {
            // Наклоняем кости и кресло вокруг общей задней оси. Коллайдер остаётся вертикальным.
            Vector3 hub = (wheels[0].position + wheels[1].position) * 0.5f;
            Vector3 right = transform.rotation * heading * Vector3.right;
            chair.RotateAround(hub, right, -pitch);
            pivot.RotateAround(hub, right, -pitch);
        }

        float spin = BackflipAngle();
        if (spin > 0f && spin < 360f)
        {
            // Общая ось у сиденья. Корень игрока, коллайдер и камера не кувыркаются.
            Vector3 center = transform.TransformPoint(floorLocal + Vector3.up * (0.68f * scale));
            Vector3 right = transform.rotation * heading * Vector3.right;
            chair.RotateAround(center, right, -spin);
            pivot.RotateAround(center, right, -spin);
        }
    }

    private void Finish()
    {
        if (!IsActive) return;
        ClearHop();
        SetRideAxes(false);
        RestoreChairYaw();
        phase = Phase.Walking;
#if UNITY_2022_3_OR_NEWER
        if (raisedVelocityLimit && body) body.maxLinearVelocity = previousVelocityLimit;
        raisedVelocityLimit = false;
#endif
        if (chair) chair.gameObject.SetActive(false);
        if (graph.IsValid()) graph.Destroy();
        if (anim)
        {
            anim.runtimeAnimatorController = savedController;
            anim.applyRootMotion = savedRootMotion;
            anim.cullingMode = savedCulling;
            if (anim.isActiveAndEnabled && savedController)
            {
                anim.Rebind();
                anim.Play(idleHash, 0, 0f);
                anim.Update(0f);
            }
        }
        foreach (var script in paused) if (script) script.enabled = true;
        paused.Clear();
    }

    private void OnDisable() { supports.Clear(); Finish(); }
    private void OnDestroy() { Finish(); if (chair) Destroy(chair.gameObject); }
}
