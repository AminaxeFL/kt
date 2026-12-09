using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomsManager : MonoBehaviour
{
    public Transform gridContainer;
    public RoomItemUI roomPrefab;
    public TMP_InputField roomCountInput;
    public Button applyCountButton;
    public Button resetButton;
    public Button runMethodsButton;

    public RoomData[] rooms = new RoomData[]
    {
        new RoomData(3, "Смит", true),
        new RoomData(5, "Иванов", false),
        new RoomData(7, "Смит", true),
        new RoomData(12, "Петров", false),
        new RoomData(9, "Анна", true),
        new RoomData(14, "Олег", false)
    };

    private RoomData[] initialRooms;
    private readonly List<RoomItemUI> spawnedPanels = new List<RoomItemUI>();

    private void Start()
    {
        initialRooms = CloneRooms(rooms);
        roomCountInput.text = rooms.Length.ToString();

        applyCountButton.onClick.AddListener(ApplyRoomCount);
        resetButton.onClick.AddListener(ResetToInitial);
        runMethodsButton.onClick.AddListener(RunAllMethods);

        RebuildGrid();
    }

    public void ApplyRoomCount()
    {
        if (!int.TryParse(roomCountInput.text, out int newCount))
            return;

        if (newCount < 0)
            newCount = 0;

        RoomData[] resized = new RoomData[newCount];
        for (int i = 0; i < newCount; i++)
        {
            if (i < rooms.Length)
            {
                resized[i] = rooms[i];
            }
            else
            {
                resized[i] = new RoomData(i + 1, "Жилец " + (i + 1), false);
            }
        }

        rooms = resized;
        RebuildGrid();
    }

    public void ResetToInitial()
    {
        rooms = CloneRooms(initialRooms);
        roomCountInput.text = rooms.Length.ToString();
        RebuildGrid();
    }

    public void RunAllMethods()
    {
        CountResidentsWithPets();
        CountSmithResidents();
        CountSingleDigitRooms();
        ReverseResidentsOrder();
        RemoveRoomsDivisibleByThree();
        SwapLastPetWithLowestRoom();
    }

    private void CountResidentsWithPets()
    {
        int count = 0;
        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i].hasPet)
            {
                count++;
            }
        }

        Debug.Log("Количество жильцов с животными: " + count);
    }

    private void CountSmithResidents()
    {
        int count = 0;
        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i].residentName == "Смит")
            {
                count++;
            }
        }

        Debug.Log("Количество жильцов с именем \"Смит\": " + count);
    }

    private void CountSingleDigitRooms()
    {
        int count = 0;
        for (int i = 0; i < rooms.Length; i++)
        {
            int num = Mathf.Abs(rooms[i].roomNumber);
            if (num < 10)
            {
                count++;
            }
        }

        Debug.Log("Количество комнат с однозначными номерами: " + count);
    }

    private void ReverseResidentsOrder()
    {
        int left = 0;
        int right = rooms.Length - 1;

        while (left < right)
        {
            string tempName = rooms[left].residentName;
            bool tempPet = rooms[left].hasPet;

            rooms[left].residentName = rooms[right].residentName;
            rooms[left].hasPet = rooms[right].hasPet;

            rooms[right].residentName = tempName;
            rooms[right].hasPet = tempPet;

            left++;
            right--;
        }

        RefreshAllPanels();
    }

    private void RemoveRoomsDivisibleByThree()
    {
        List<RoomData> keptRooms = new List<RoomData>();
        List<RoomItemUI> keptPanels = new List<RoomItemUI>();

        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i].roomNumber % 3 == 0)
            {
                Destroy(spawnedPanels[i].gameObject);
            }
            else
            {
                keptRooms.Add(rooms[i]);
                keptPanels.Add(spawnedPanels[i]);
            }
        }

        rooms = keptRooms.ToArray();
        spawnedPanels.Clear();
        spawnedPanels.AddRange(keptPanels);
        roomCountInput.text = rooms.Length.ToString();
    }

    private void SwapLastPetWithLowestRoom()
    {
        if (rooms.Length < 2)
            return;

        int lastPetIndex = -1;
        for (int i = rooms.Length - 1; i >= 0; i--)
        {
            if (rooms[i].hasPet)
            {
                lastPetIndex = i;
                break;
            }
        }

        if (lastPetIndex == -1)
            return;

        int lowestRoomIndex = 0;
        for (int i = 1; i < rooms.Length; i++)
        {
            if (rooms[i].roomNumber < rooms[lowestRoomIndex].roomNumber)
            {
                lowestRoomIndex = i;
            }
        }

        string tempName = rooms[lastPetIndex].residentName;
        bool tempPet = rooms[lastPetIndex].hasPet;

        rooms[lastPetIndex].residentName = rooms[lowestRoomIndex].residentName;
        rooms[lastPetIndex].hasPet = rooms[lowestRoomIndex].hasPet;

        rooms[lowestRoomIndex].residentName = tempName;
        rooms[lowestRoomIndex].hasPet = tempPet;

        RefreshAllPanels();
    }

    private void RebuildGrid()
    {
        for (int i = 0; i < spawnedPanels.Count; i++)
        {
            Destroy(spawnedPanels[i].gameObject);
        }
        spawnedPanels.Clear();

        for (int i = 0; i < rooms.Length; i++)
        {
            RoomItemUI panel = Instantiate(roomPrefab, gridContainer);
            panel.Bind(rooms[i]);
            spawnedPanels.Add(panel);
        }
    }

    private void RefreshAllPanels()
    {
        for (int i = 0; i < spawnedPanels.Count; i++)
        {
            spawnedPanels[i].RefreshUI();
        }
    }

    private static RoomData[] CloneRooms(RoomData[] source)
    {
        RoomData[] copy = new RoomData[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            copy[i] = new RoomData(source[i].roomNumber, source[i].residentName, source[i].hasPet);
        }
        return copy;
    }
}
