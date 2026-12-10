using UnityEngine;

[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float minimumIntensityRelative = 0.8f;
    [SerializeField, Range(0f, 1f)] private float minimumRangeRelative = 0.6f;
    [SerializeField] private float fadeInDuration = 0.1f;
    [SerializeField] private float fadeOutDuration = 0.5f;
    [SerializeField] private float flickerFrequency = 1f;

    private Light lightComponent;
    private float baseIntensity;
    private float baseRange;
    private float level = 1f;
    private float targetLevel = 1f;
    private float nextFlickerTimer;
    private bool isDropping;

    private void Awake()
    {
        lightComponent = GetComponent<Light>();
        baseIntensity = lightComponent.intensity;
        baseRange = lightComponent.range;
        ScheduleNextFlicker();
    }

    private void Update()
    {
        if (isDropping)
        {
            level = fadeOutDuration <= 0f
                ? targetLevel
                : Mathf.MoveTowards(level, targetLevel, (1f - targetLevel) / fadeOutDuration * Time.deltaTime);

            isDropping = level > targetLevel;
        }
        else if (level < 1f)
        {
            level = fadeInDuration <= 0f
                ? 1f
                : Mathf.MoveTowards(level, 1f, (1f - targetLevel) / fadeInDuration * Time.deltaTime);
        }
        else
        {
            nextFlickerTimer -= Time.deltaTime;

            if (nextFlickerTimer <= 0f)
            {
                targetLevel = Random.Range(0f, 1f);
                isDropping = true;
                ScheduleNextFlicker();
            }
        }

        lightComponent.intensity = Mathf.Lerp(minimumIntensityRelative * baseIntensity, baseIntensity, level);
        lightComponent.range = Mathf.Lerp(minimumRangeRelative * baseRange, baseRange, level);
    }

    private void ScheduleNextFlicker()
    {
        nextFlickerTimer = Random.Range(0.5f, 1.5f) / flickerFrequency;
    }
}