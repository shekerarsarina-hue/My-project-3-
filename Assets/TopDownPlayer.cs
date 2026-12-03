using UnityEngine;
using UnityEngine.InputSystem;

public class TopDownPlayer : MonoBehaviour
{
    [SerializeField] private float _speed = 4f;

    private CharacterController _controller;
    private Vector2 _move;

    private void Awake()
    {
        _controller = 
            GetComponent<CharacterController>();
    }

    public void OnMove(
        InputAction.CallbackContext context)
    {
        _move = context.canceled
            ? Vector2.zero
            : context.ReadValue<Vector2>();
    }

    private void Update()
    {
        Vector3 direction =
            new Vector3(_move.x, 0f, _move.y);
        Vector3 step =
            direction * _speed * Time.deltaTime;
        _controller.Move(step);

    }
   
}
