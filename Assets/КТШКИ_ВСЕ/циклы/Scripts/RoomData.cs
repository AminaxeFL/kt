using System;

[Serializable]
public class RoomData
{
    public int roomNumber;
    public string residentName;
    public bool hasPet;

    public RoomData(int roomNumber, string residentName, bool hasPet)
    {
        this.roomNumber = roomNumber;
        this.residentName = residentName;
        this.hasPet = hasPet;
    }
}
