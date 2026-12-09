using TMPro;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    public string unitName = "Unit";
    public int health = 100;
    public int level = 1;

    public TextMeshProUGUI nameText;
    public TextMeshProUGUI healthText;
    public TextMeshProUGUI levelText;

    private void Start()
    {
        RefreshUI();
    }

    public void SetStats(string newName, int newHealth, int newLevel)
    {
        unitName = newName;
        health = newHealth;
        level = newLevel;
        RefreshUI();
    }

    public void RefreshUI()
    {
        nameText.text = unitName;
        healthText.text = "HP: " + health;
        levelText.text = "LVL: " + level;
    }
}
