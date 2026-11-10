using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class DayNightCycle : MonoBehaviour
{
    public Light sun;
    public Volume volumeDay;
    public Volume volumeNight;
    public float transitionSpeed = 2f;
    public bool isDay = true;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            ToggleDayNight();
        }

        SmoothTransition();
    }

    private void ToggleDayNight()
    {
        isDay = !isDay;
    }

    private void SmoothTransition()
    {
        float targetDayWeight = isDay ? 1f : 0f;
        float targetNightWeight = isDay ? 0f : 1f;
        
        volumeDay.weight = Mathf.MoveTowards(volumeDay.weight, targetDayWeight, Time.deltaTime * transitionSpeed);
        
        volumeNight.weight = Mathf.MoveTowards(volumeNight.weight, targetNightWeight, Time.deltaTime * transitionSpeed);
    }
}