using UnityEngine;

// One playable map for the map picker on the character select screen.
// Create: right click in the Project window > Create > Game > Map Data.
[CreateAssetMenu(fileName = "NewMap", menuName = "Game/Map Data")]
public class MapData : ScriptableObject
{
    public string displayName = "New Map";
    [Tooltip("Exactly the name of the scene (it must be in File > Build Profiles > Scene List).")]
    public string sceneName;
    [TextArea(2, 4)]
    public string description;
    public Sprite previewImage;
}
