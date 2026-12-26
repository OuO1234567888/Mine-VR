using UnityEngine;

public class PickaxeSwing : MonoBehaviour
{
    [SerializeField] private float swingDuration = 0.5f;
    [SerializeField] private float swingAngle = 10f;

    private PlayerController player;
    private Quaternion restRotation;
    private float elapsed;

    private void Awake()
    {
        restRotation = transform.localRotation;
        player = GetComponentInParent<PlayerController>();

        if (player == null)
            Debug.LogError("PickaxeSwing 必須放在 PlayerController 底下。", this);
    }

    private void Update()
    {
        if (player == null)
            return;

        if (!player.IsMining)
        {
            elapsed = 0f;
            transform.localRotation = restRotation;
            return;
        }

        elapsed += Time.deltaTime;
        float phase = Mathf.Repeat(elapsed / swingDuration, 1f);

        float angle = phase < 0.5f
            ? Mathf.Lerp(0f, swingAngle, phase * 2f)
            : Mathf.Lerp(swingAngle, 0f, (phase - 0.5f) * 2f);

        transform.localRotation = restRotation * Quaternion.Euler(angle, 0f, 0f);
    }
}