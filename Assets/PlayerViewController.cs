using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(
    typeof(CharacterController), typeof(PlayerInput))]

public class PlayerViewController : MonoBehaviour
{
    [SerializeField] Transform cameraPivot;
    [SerializeField] float moveSpeed = 5f;
    [SerializeField] float sensitivity = 0.12f;
    [SerializeField] float minPitch = -75f;
    [SerializeField] float gravity = -18f;

    CharacterController controller;
    InputAction look;
    Vector2 move;
    float pitch;
    float verticalSpeed;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        controller = GetComponent<CharacterController>();
        look = GetComponent<PlayerInput>().actions
            .FindAction("Player/Look", true);
        Cursor.lockState = CursorLockMode.Locked;     
    }

    public void OnMove(InputAction.CallbackContext ctx)
    {
        move = ctx.canceled
            ? Vector2.zero : ctx.ReadValue<Vector2>();
    }

    void LookAround()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;
        Vector2 delta = look.ReadValue<Vector2>() * sensitivity;
        transform.Rotate(Vector3.up, delta.x, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y, minPitch, 75f);
       cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
    // Update is called once per frame
    void Update()
    {
        LookAround();
        MovePlayer();
        
    }
    void MovePlayer()
    {
        Vector3 velocity = (transform.right * move.x
            + transform.forward * move.y) * moveSpeed;

        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -2f;

        verticalSpeed += gravity * Time.deltaTime;
        velocity.y = verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
    }
}
