using UnityEngine;

public class AbilityController : MonoBehaviour
{
    public AbilitySlot firstAbility;
    public AbilitySlot secondAbility;
    public AbilitySlot thirdAbility;
    public TargetObjectEffects targetEffects;

    private void Start()
    {
        firstAbility.button.onClick.AddListener(UseFirst);
        secondAbility.button.onClick.AddListener(UseSecond);
        thirdAbility.button.onClick.AddListener(UseThird);
    }

    private void UseFirst()
    {
        if (firstAbility.onCooldown)
            return;

        firstAbility.StartCooldown();
        targetEffects.ChangeColor();
    }

    private void UseSecond()
    {
        if (secondAbility.onCooldown)
            return;

        secondAbility.StartCooldown();
        targetEffects.ScalePulse();
    }

    private void UseThird()
    {
        if (thirdAbility.onCooldown)
            return;

        thirdAbility.StartCooldown();
        targetEffects.SpinJump();
    }
}
