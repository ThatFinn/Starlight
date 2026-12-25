using Starlight.Saving;

namespace Starlight.Storage;

public class StarlightGordoLocation : SubSave
{
    [StoreInSave] public string Gordo;
    [StoreInSave] public Vector3 Position;
    [StoreInSave] public Quaternion Rotation;
    [StoreInSave] public string SceneName;

    public StarlightGordoLocation(string gordo, Vector3 position, Quaternion rotation, string sceneName)
    {
        this.Gordo = gordo;
        this.Position = position;
        this.Rotation = rotation;
        this.SceneName = sceneName;
    }
    public StarlightGordoLocation() {}
}