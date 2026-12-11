using UnityEngine;
using UnityEngine.InputSystem;

public class MenuBehavior : MonoBehaviour
{
    [SerializeField] InputActionReference triggerAction;
    [SerializeField] GameObject menu;
    [SerializeField] bool holdToShow = false;

     void OnEnable()
    {
        triggerAction.action.Enable();
        triggerAction.action.performed += OnPressed;
        triggerAction.action.canceled += OnReleased;
        menu.SetActive(false);
    }

    void OnDisable()
    {
        triggerAction.action.performed -= OnPressed;
        triggerAction.action.canceled -= OnReleased;
    }

    void OnPressed(InputAction.CallbackContext _)
    {
        menu.SetActive(holdToShow || !menu.activeSelf);
    }

    void OnReleased(InputAction.CallbackContext _)
    {
        if (holdToShow) menu.SetActive(false);
    }
}
