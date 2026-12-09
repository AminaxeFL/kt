using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EnemyChanger : MonoBehaviour
{
    public TMP_InputField inputField;
    public Button filterHealthButton;
    public Button filterLevelButton;
    public Button resetButton;
    public Button makeBossButton;

    private Enemy[] enemies;
    private string[] initialNames;
    private int[] initialHealth;
    private int[] initialLevels;

    private void Start()
    {
        enemies = FindObjectsByType<Enemy>();
        initialNames = new string[enemies.Length];
        initialHealth = new int[enemies.Length];
        initialLevels = new int[enemies.Length];

        for (int i = 0; i < enemies.Length; i++)
        {
            initialNames[i] = enemies[i].unitName;
            initialHealth[i] = enemies[i].health;
            initialLevels[i] = enemies[i].level;
        }

        filterHealthButton.onClick.AddListener(FilterByHealth);
        filterLevelButton.onClick.AddListener(FilterByLevel);
        resetButton.onClick.AddListener(ResetAll);
        makeBossButton.onClick.AddListener(PromoteToBoss);
    }

    public void FilterByHealth()
    {
        if (!int.TryParse(inputField.text, out int minHealth))
            return;

        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].gameObject.SetActive(enemies[i].health > minHealth);
        }
    }

    public void FilterByLevel()
    {
        if (!int.TryParse(inputField.text, out int targetLevel))
            return;

        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].gameObject.SetActive(enemies[i].level == targetLevel);
        }
    }

    public void ResetAll()
    {
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].gameObject.SetActive(true);
            enemies[i].SetStats(initialNames[i], initialHealth[i], initialLevels[i]);
        }
    }

    public void PromoteToBoss()
    {
        string targetName = inputField.text;

        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i].unitName == targetName)
            {
                enemies[i].SetStats("Boss", enemies[i].health * 3, enemies[i].level + 1);
            }
        }
    }
}
