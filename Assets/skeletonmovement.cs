using UnityEngine;
using UnityEngine.InputSystem;

public class SkeletonMovement : MonoBehaviour
{
    [Header("Скорость и прыжок")]
    public float speed = 3f;
    public float runSpeed = 6f;
    public float jumpForce = 5f;
    public float rotationSpeed = 12f;

    [Header("Инвалидная коляска (клавиша R)")]
    public float wheelchairSpeed = 5f;
    public float wheelchairBoostSpeed = 10f;
    public GameObject wheelchairModel;

    [Header("Камера (если не указать, возьмет Main Camera)")]
    public Transform cameraTransform;

    [Header("Танец 1 (кодом на клавишу 1)")]
    public AudioSource danceMusic;
    public float salsaTempo = 5.5f;

    [Header("Танец 2 (анимацией на клавишу 2)")]
    public AudioSource danceMusic2;

    private Animator animator;
    private Rigidbody rb;
    private bool isGrounded = true;

    private bool isDancing1 = false;
    private bool isDancing2 = false;
    private bool isInWheelchair = false;
    private float danceTime = 0f;

    private Transform pelvis;
    private Transform spine;
    private Transform head;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform leftForearm;
    private Transform rightForearm;
    private Transform leftThigh;
    private Transform rightThigh;
    private Transform leftCalf;
    private Transform rightCalf;

    void Start()
    {
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody>();

        if (danceMusic == null)
            danceMusic = GetComponent<AudioSource>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (wheelchairModel != null)
            wheelchairModel.SetActive(false);

        pelvis = FindBoneContaining("Pelvis");
        spine = FindBoneContaining("Spine1");
        if (spine == null) spine = FindBoneContaining("Spine");
        head = FindBoneContaining("Head");

        leftUpperArm = FindBoneContaining("L UpperArm", "L_UpperArm");
        rightUpperArm = FindBoneContaining("R UpperArm", "R_UpperArm");
        leftForearm = FindBoneContaining("L Forearm", "L_Forearm");
        rightForearm = FindBoneContaining("R Forearm", "R_Forearm");

        leftThigh = FindBoneContaining("L Thigh", "L_Thigh");
        rightThigh = FindBoneContaining("R Thigh", "R_Thigh");
        leftCalf = FindBoneContaining("L Calf", "L_Calf");
        rightCalf = FindBoneContaining("R Calf", "R_Calf");
    }

    Transform FindBoneContaining(params string[] keywords)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            foreach (string key in keywords)
            {
                if (t.name.EndsWith(key) || t.name.Contains(key))
                    return t;
            }
        }
        return null;
    }

    void Update()
    {
        Vector2 input = Vector2.zero;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
                input.y += 1;

            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                input.y -= 1;

            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                input.x += 1;

            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                input.x -= 1;
        }

        Vector3 movement = Vector3.zero;
        if (cameraTransform != null)
        {
            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;

            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            movement = (camForward * input.y + camRight * input.x);
        }
        else
        {
            movement = new Vector3(input.x, 0f, input.y);
        }

        bool isMoving = movement.sqrMagnitude > 0.001f;
        bool isRunning = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

        float currentSpeed;
        if (isInWheelchair)
            currentSpeed = isRunning ? wheelchairBoostSpeed : wheelchairSpeed;
        else
            currentSpeed = isRunning ? runSpeed : speed;

        if (isMoving)
        {
            StopAllDances();

            Vector3 moveDir = movement.normalized;
            transform.position += moveDir * currentSpeed * Time.deltaTime;

            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", isMoving);
            animator.SetBool("isRunning", !isInWheelchair && isRunning && isMoving);
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                ToggleWheelchair();
            }

            if (Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                if (!isDancing1)
                    StartDance1();
                else
                    StopAllDances();
            }

            if (Keyboard.current.digit2Key.wasPressedThisFrame)
            {
                if (!isDancing2)
                    StartDance2();
                else
                    StopAllDances();
            }

            if (Keyboard.current.leftCtrlKey.wasPressedThisFrame && animator != null && !isInWheelchair)
            {
                StopAllDances();
                animator.SetTrigger("Slide");
            }

            if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
            {
                StopAllDances();
                isGrounded = false;
                if (rb != null)
                    rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

                if (animator != null && !isInWheelchair)
                    animator.SetTrigger("Jump");
            }

            if (Keyboard.current.qKey.wasPressedThisFrame && animator != null && !isInWheelchair)
            {
                StopAllDances();
                animator.SetTrigger("Backflip");
            }
        }
    }

    void ToggleWheelchair()
    {
        StopAllDances();
        isInWheelchair = !isInWheelchair;

        if (animator != null)
            animator.SetBool("IsInWheelchair", isInWheelchair);

        if (wheelchairModel != null)
            wheelchairModel.SetActive(isInWheelchair);
    }

    void ExitWheelchair()
    {
        if (!isInWheelchair) return;
        isInWheelchair = false;

        if (animator != null)
            animator.SetBool("IsInWheelchair", false);

        if (wheelchairModel != null)
            wheelchairModel.SetActive(false);
    }

    void LateUpdate()
    {
        if (!isDancing1) return;

        danceTime += Time.deltaTime * salsaTempo;

        float beat = Mathf.Sin(danceTime);
        float quickStep = Mathf.Sin(danceTime * 2f);
        float hipSway = Mathf.Cos(danceTime);

        if (pelvis != null)
            pelvis.localRotation *= Quaternion.Euler(quickStep * 6f, beat * 24f, hipSway * 14f);

        if (spine != null)
            spine.localRotation *= Quaternion.Euler(-quickStep * 5f, -beat * 20f, -hipSway * 10f);

        if (head != null)
            head.localRotation *= Quaternion.Euler(Mathf.Abs(beat) * 8f, beat * 18f, -hipSway * 6f);

        float leftStep = Mathf.Max(0f, beat);
        float rightStep = Mathf.Max(0f, -beat);

        if (leftThigh != null)
            leftThigh.localRotation *= Quaternion.Euler(0f, 0f, -leftStep * 28f);
        if (leftCalf != null)
            leftCalf.localRotation *= Quaternion.Euler(0f, 0f, leftStep * 45f);

        if (rightThigh != null)
            rightThigh.localRotation *= Quaternion.Euler(0f, 0f, -rightStep * 28f);
        if (rightCalf != null)
            rightCalf.localRotation *= Quaternion.Euler(0f, 0f, rightStep * 45f);

        if (leftUpperArm != null)
            leftUpperArm.localRotation *= Quaternion.Euler(25f + rightStep * 15f, -beat * 25f, -35f);

        if (rightUpperArm != null)
            rightUpperArm.localRotation *= Quaternion.Euler(-25f - leftStep * 15f, -beat * 25f, 35f);

        if (leftForearm != null)
            leftForearm.localRotation *= Quaternion.Euler(0f, 35f, -65f + quickStep * 15f);

        if (rightForearm != null)
            rightForearm.localRotation *= Quaternion.Euler(0f, -35f, 65f - quickStep * 15f);
    }

    void StartDance1()
    {
        ExitWheelchair();
        StopAllDances();
        isDancing1 = true;
        danceTime = 0f;
        if (danceMusic != null && !danceMusic.isPlaying)
            danceMusic.Play();
    }

    void StartDance2()
    {
        ExitWheelchair();
        StopAllDances();
        isDancing2 = true;
        if (animator != null)
            animator.SetBool("isDancing2", true);

        AudioSource track = danceMusic2 != null ? danceMusic2 : danceMusic;
        if (track != null && !track.isPlaying)
            track.Play();
    }

    void StopAllDances()
    {
        isDancing1 = false;

        if (isDancing2)
        {
            isDancing2 = false;
            if (animator != null)
                animator.SetBool("isDancing2", false);
        }

        if (danceMusic != null && danceMusic.isPlaying)
            danceMusic.Stop();

        if (danceMusic2 != null && danceMusic2.isPlaying)
            danceMusic2.Stop();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
        }
    }
}

