using UnityEngine;

public class SettingsAppVisibility : MonoBehaviour
{
    [Tooltip("The home screen content to hide while this app is open (PhoneContainer > ScrollView, or just Content)")]
    [SerializeField] private GameObject homeContent;

    void OnEnable()
    {
        if (homeContent != null) homeContent.SetActive(false);
    }

    void OnDisable()
    {
        if (homeContent != null) homeContent.SetActive(true);
    }
}