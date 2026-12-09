using UnityEngine;

public class BubbleSortCubes : MonoBehaviour
{
    public Transform[] cubes;
    public Vector3 lineStart = new Vector3(-6f, 1f, 0f);
    public float spacing = 2.5f;

    private void Start()
    {
        SortAndLineUp();
    }

    public void SortAndLineUp()
    {
        for (int i = 0; i < cubes.Length - 1; i++)
        {
            for (int j = 0; j < cubes.Length - 1 - i; j++)
            {
                if (cubes[j].localScale.x < cubes[j + 1].localScale.x)
                {
                    Transform temp = cubes[j];
                    cubes[j] = cubes[j + 1];
                    cubes[j + 1] = temp;
                }
            }
        }

        for (int i = 0; i < cubes.Length; i++)
        {
            float halfHeight = cubes[i].localScale.y * 0.5f;
            cubes[i].position = new Vector3(lineStart.x + i * spacing, halfHeight, lineStart.z);
        }
    }
}
