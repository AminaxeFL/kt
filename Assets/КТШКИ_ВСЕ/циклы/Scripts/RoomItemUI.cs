using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomItemUI : MonoBehaviour
{
    public TMP_InputField roomNumberInput;
    public TMP_InputField residentNameInput;
    public Toggle hasPetToggle;

    private RoomData data;

    public void Bind(RoomData roomData)
    {
        data = roomData;
        RefreshUI();

        roomNumberInput.onEndEdit.RemoveAllListeners();
        residentNameInput.onEndEdit.RemoveAllListeners();
        hasPetToggle.onValueChanged.RemoveAllListeners();

        roomNumberInput.onEndEdit.AddListener(OnRoomNumberChanged);
        residentNameInput.onEndEdit.AddListener(OnResidentNameChanged);
        hasPetToggle.onValueChanged.AddListener(OnHasPetChanged);
    }

    public void RefreshUI()
    {
        roomNumberInput.text = data.roomNumber.ToString();
        residentNameInput.text = data.residentName;
        hasPetToggle.isOn = data.hasPet;
    }

    private void OnRoomNumberChanged(string value)
    {
        if (int.TryParse(value, out int num))
        {
            data.roomNumber = num;
        }
        else
        {
            roomNumberInput.text = data.roomNumber.ToString();
        }
    }

    private void OnResidentNameChanged(string value)
    {
        data.residentName = value;
    }

    private void OnHasPetChanged(bool value)
    {
        data.hasPet = value;
    }
}
