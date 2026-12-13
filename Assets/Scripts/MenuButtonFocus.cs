using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class MenuButtonFocus : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [SerializeField] private MainMenuUI menu;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            GetComponent<Button>().Select();
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (menu != null) menu.PlayFocus();
    }
}
