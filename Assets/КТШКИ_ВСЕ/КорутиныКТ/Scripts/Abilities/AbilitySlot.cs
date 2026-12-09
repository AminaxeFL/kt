using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AbilitySlot : MonoBehaviour
{
    public float cooldownDuration;
    public Button button;
    public Image cooldownOverlay;
    public TextMeshProUGUI cooldownText;

    public bool onCooldown;
    private float timer;

    private void Start()
    {
        cooldownOverlay.fillAmount = 0f;
        cooldownText.text = "";
        button.interactable = true;
    }

    private void Update()
    {
        if (!onCooldown)
            return;

        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            timer = 0f;
            onCooldown = false;
            cooldownOverlay.fillAmount = 0f;
            cooldownText.text = "";
            button.interactable = true;
            return;
        }

        cooldownOverlay.fillAmount = timer / cooldownDuration;
        cooldownText.text = timer.ToString("0.0");
    }

    public void StartCooldown()
    {
        timer = cooldownDuration;
        onCooldown = true;
        button.interactable = false;
        cooldownOverlay.fillAmount = 1f;
        cooldownText.text = timer.ToString("0.0");
    }
}
