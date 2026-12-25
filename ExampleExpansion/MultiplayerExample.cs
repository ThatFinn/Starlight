using Starlight.Networking;
using Starlight.Prism.Creators;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace StarlightExampleExpansion;

// Everything in here also works in singleplayer and without Ranching Together installed
// The whole guide is in MULTIPLAYER.md

public static class MultiplayerExample
{
    // The same for everyone, also for players who join later
    private static readonly SyncedValue<int> PartyLevel = new(0);

    // Something that happens for everyone, as a value you can pass around
    private static readonly StarlightAction<Vector3, float> Shockwave = new((position, power) => Log($"Boom at {position} with {power}"));

    // Call it like any other method, it runs on every machine
    [MultiplayerSync]
    public static void StartParty(GameObject slime, int guests)
    {
        Log($"{Multiplayer.Caller.Name} started a party with {guests} guests");

        // Spawning, removing, currency and inventories are shared by Ranching Together already,
        // so this only really happens for the one who started it
        sceneContext.PlayerState.AddCurrency(gameContext.LookupDirector._currencyList[0].TryCast<Il2CppMonomiPark.SlimeRancher.Economy.ICurrency>(), 10);

        Shockwave.Run(slime.transform.position, 5f);
        CountParty();
        Celebrate();
    }

    // Only the host counts, or two parties at once would count as one
    [MultiplayerSync(SyncMode.Host)]
    private static void CountParty() => PartyLevel.Value++;

    // StartParty calls this, but it must not happen for everyone else
    [MultiplayerSkip]
    private static void Celebrate() => Log("Only I can see this");

    public static void CreateSlime()
    {
        PrismSlimeCreatorV02.Create(new SlimeRequest
        {
            Name        = "Party",
            DisplayName = AddTranslation("Party Slime"),
            Components  = new[]
            {
                ComponentEdit.Add<PartyMood>(),

                // For a component you can't put attributes on, or one that needs more than they can do
                ComponentEdit.Add<Spinner>(spinner => spinner.Speed = 90f, new ComponentSync<Spinner>
                {
                    RunsOn   = SyncMode.Owner,
                    Values   = { spinner => spinner.Speed, spinner => spinner.Angle },
                    Received = spinner => spinner.Show()
                })
            },
            Actions = new SlimeActions
            {
                // Everyone sees it
                CustomEatAction = [MultiplayerSync] (ate) => ate.Slime.GetComponent<PartyMood>().Cheer(),

                // Stays where it happened, the plorts it spawns are shared anyway
                CustomProduceAction = produced => Log(produced.IsMultiplayer ? $"{produced.Count} plorts for everyone" : $"{produced.Count} plorts")
            }
        });
    }
}

[InjectIntoIL]
public class PartyMood : MonoBehaviour
{
    // Whoever simulates the slime sends it, everyone else gets it and then Show is called
    [MultiplayerSync(Changed = nameof(Show))]
    public float Mood;

    // Slimes are simulated by whoever is near them, the others are shown the result
    [MultiplayerSkip(SkipOn.NotOwned)]
    public void Update() => Mood -= Time.deltaTime;

    public void Cheer() => transform.localScale = Vector3.one * 1.2f;

    private void Show() => Log($"The mood is now {Mood}");
}

[InjectIntoIL]
public class Spinner : MonoBehaviour
{
    public float Speed;
    public float Angle;

    public void Update()
    {
        Angle += Speed * Time.deltaTime;
        Show();
    }

    public void Show() => transform.localRotation = Quaternion.Euler(0f, Angle, 0f);
}