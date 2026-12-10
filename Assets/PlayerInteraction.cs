using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] Transform cameraPivot;
    [SerializeField] float distance = 3f;
    [SerializeField] LayerMask raycastMask; 

    public void OnInteract(
        InputAction.CallbackContext ctx)
    {
        if (ctx.performed)
            TryInteract();
    }
        
   void TryInteract()
   {

        Debug.DrawRay(cameraPivot.position,
            cameraPivot.forward * distance,
            Color.green, 2f);
    
        if (Physics.Raycast(cameraPivot.position,
            cameraPivot.forward, out RaycastHit hit,
            distance, raycastMask,
            QueryTriggerInteraction.Ignore))
        {
            Interactable target = hit.collider
                .GetComponentInParent<Interactable>();
            if (target != null)
                target.Interact();
        }
        
   }
}
