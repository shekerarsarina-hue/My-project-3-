using UnityEngine;
using UnityEngine.InputSystem;

public class SkeletonMovement : MonoBehaviour
{
    [Header("Скорость и прыжок")]
    public float speed = 3f;
    public float runSpeed = 6f;
    public float jumpForce = 5f;
    public float rotationSpeed = 12f;

    [Header("Камера (если не указать, возьмет Main Camera)")]
    public Transform cameraTransform;

    [Header("Музыка и танец")]
    public AudioSource danceMusic;
    public float danceSpeed = 6f;

    private Animator animator;
    private Rigidbody rb;
    private bool isGrounded = true;
    private bool isDancing = false;
    private float danceTime = 0f;

    private Transform spine;
    private Transform head;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform leftForearm;
    private Transform rightForearm;
    private Transform pelvis;

    void Start()
    {
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody>();

        if (danceMusic == null)
            danceMusic = GetComponent<AudioSource>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        pelvis = FindBoneContaining("Pelvis");
        spine = FindBoneContaining("Spine1");
        if (spine == null) spine = FindBoneContaining("Spine");
        head = FindBoneContaining("Head");
        leftUpperArm = FindBoneContaining("L UpperArm", "L_UpperArm");
        rightUpperArm = FindBoneContaining("R UpperArm", "R_UpperArm");
        leftForearm = FindBoneContaining("L Forearm", "L_Forearm");
        rightForearm = FindBoneContaining("R Forearm", "R_Forearm");

        Debug.Log($"Найдены кости для танца: Голова={head != null}, Спина={spine != null}, Л.Рука={leftUpperArm != null}, П.Рука={rightUpperArm != null}");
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
        float currentSpeed = isRunning ? runSpeed : speed;

        if (isMoving)
        {
            StopDance();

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
            animator.SetBool("isRunning", isRunning && isMoving);
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                if (!isDancing)
                    StartDance();
                else
                    StopDance();
            }

            if (Keyboard.current.leftCtrlKey.wasPressedThisFrame && animator != null)
            {
                StopDance();
                animator.SetTrigger("Slide");
            }

            if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
            {
                StopDance();
                isGrounded = false;
                if (rb != null)
                    rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
                if (animator != null)
                    animator.SetTrigger("Jump");
            }

            if (Keyboard.current.qKey.wasPressedThisFrame && animator != null)
            {
                StopDance();
                animator.SetTrigger("Backflip");
            }
        }
    }

    void LateUpdate()
    {
        if (!isDancing) return;

        danceTime += Time.deltaTime * danceSpeed;
        float wave = Mathf.Sin(danceTime);
        float doubleWave = Mathf.Sin(danceTime * 2f);

        if (pelvis != null)
            pelvis.localRotation *= Quaternion.Euler(0f, wave * 20f, doubleWave * 10f);

        if (spine != null)
            spine.localRotation *= Quaternion.Euler(doubleWave * 12f, -wave * 18f, wave * 15f);

        if (head != null)
            head.localRotation *= Quaternion.Euler(doubleWave * 18f, wave * 25f, 0f);

        if (leftUpperArm != null)
            leftUpperArm.localRotation *= Quaternion.Euler(0f, wave * 40f, -60f + doubleWave * 25f);

        if (rightUpperArm != null)
            rightUpperArm.localRotation *= Quaternion.Euler(0f, wave * 40f, 60f - doubleWave * 25f);

        if (leftForearm != null)
            leftForearm.localRotation *= Quaternion.Euler(0f, 0f, -50f + wave * 30f);

        if (rightForearm != null)
            rightForearm.localRotation *= Quaternion.Euler(0f, 0f, 50f - wave * 30f);
    }

    void StartDance()
    {
        isDancing = true;
        danceTime = 0f;
        Debug.Log("Танец запущен!");
        if (danceMusic != null && !danceMusic.isPlaying)
            danceMusic.Play();
    }

    void StopDance()
    {
        if (!isDancing) return;
        isDancing = false;
        if (danceMusic != null && danceMusic.isPlaying)
            danceMusic.Stop();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
        }
    }
}


