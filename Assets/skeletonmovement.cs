
using UnityEngine;
using UnityEngine.InputSystem;

public class SkeletonMovement : MonoBehaviour
{
    public float speed = 3f;
    public float runSpeed = 6f;
    public float jumpForce = 5f;

    private Animator animator;
    private Rigidbody rb;

    private bool isGrounded = true;

    void Start()
    {
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody>();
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

        Vector3 movement = new Vector3(input.x, 0, input.y);

        bool isRunning = Keyboard.current != null &&
                         Keyboard.current.leftShiftKey.isPressed;

        float currentSpeed = isRunning ? runSpeed : speed;

        if (movement.magnitude > 0)
        {
            transform.position += movement.normalized * currentSpeed * Time.deltaTime;

            Quaternion targetRotation = Quaternion.LookRotation(movement);

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                10f * Time.deltaTime
            );
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", movement.magnitude > 0);
            animator.SetBool("isRunning", isRunning && movement.magnitude > 0);
        }

        if (Keyboard.current != null)
        {
            // Скольжение на Ctrl
            if (Keyboard.current.leftCtrlKey.wasPressedThisFrame)
            {
                animator.SetTrigger("Slide");
            }

            // Прыжок на Space
            if (Keyboard.current.spaceKey.wasPressedThisFrame && isGrounded)
            {
                isGrounded = false;
                rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
                animator.SetTrigger("Jump");
            }

            // Сальто на Q
            if (Keyboard.current.qKey.wasPressedThisFrame)
            {
                animator.SetTrigger("Backflip");
            }
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
        }
    }
}





