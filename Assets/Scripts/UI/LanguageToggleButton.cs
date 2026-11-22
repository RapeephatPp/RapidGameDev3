using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class LanguageToggleButton : MonoBehaviour
{
    [SerializeField] private Button targetButton;

    private void Awake()
    {
        if (targetButton == null)
        {
            targetButton = GetComponent<Button>();
        }
    }

    private void OnEnable()
    {
        if (targetButton == null)
        {
            targetButton = GetComponent<Button>();
        }

        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(OnClicked);
            targetButton.onClick.AddListener(OnClicked);
        }
    }

    private void OnDisable()
    {
        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(OnClicked);
        }
    }

    private void OnClicked()
    {
        LocalizationManager.ToggleLanguage();
    }
}
