using TMPro;
using UnityEngine;

public class FinishTrigger : MonoBehaviour
{
    public TextMeshProUGUI statusText;

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<PlayerController>())
        {
            statusText.text = "ПОБЕДА!";
        }
    }
}
