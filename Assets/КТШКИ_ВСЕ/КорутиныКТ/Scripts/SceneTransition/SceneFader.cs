using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFader : MonoBehaviour
{
    public Image fadeImage;
    public Button transitionButton;
    public string targetSceneName;
    public bool fadeInOnStart;

    private bool isTransitioning;

    private void Start()
    {
        transitionButton.onClick.AddListener(StartSceneTransition);

        if (fadeInOnStart)
        {
            Color c = fadeImage.color;
            c.a = 1f;
            fadeImage.color = c;
            fadeImage.raycastTarget = true;
            StartCoroutine(FadeIn());
        }
        else
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
            fadeImage.raycastTarget = false;
        }
    }

    public void StartSceneTransition()
    {
        if (isTransitioning)
            return;

        isTransitioning = true;
        transitionButton.interactable = false;
        StartCoroutine(FadeOutAndLoad());
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        Color c = fadeImage.color;

        while (t < 0.8f)
        {
            t += Time.deltaTime;
            c.a = Mathf.Lerp(1f, 0f, t / 0.8f);
            fadeImage.color = c;
            yield return null;
        }

        c.a = 0f;
        fadeImage.color = c;
        fadeImage.raycastTarget = false;
    }

    private IEnumerator FadeOutAndLoad()
    {
        fadeImage.raycastTarget = true;
        float t = 0f;
        Color c = fadeImage.color;

        while (t < 0.8f)
        {
            t += Time.deltaTime;
            c.a = Mathf.Lerp(0f, 1f, t / 0.8f);
            fadeImage.color = c;
            yield return null;
        }

        c.a = 1f;
        fadeImage.color = c;
        SceneManager.LoadScene(targetSceneName);
    }
}
