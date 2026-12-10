using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour
{
    [SerializeField] UnityEvent onInteract = new UnityEvent();

    public void Interact()
    {
        onInteract.Invoke();
    }
  
}
