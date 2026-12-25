using Il2CppMonomiPark.SlimeRancher.Damage;
using Il2CppMonomiPark.SlimeRancher.DataModel;
using Il2CppMonomiPark.SlimeRancher.Drone;
using Il2CppMonomiPark.SlimeRancher.Slime;
using Il2CppMonomiPark.SlimeRancher.World;

namespace Starlight.Commands;

internal class KillCommand : StarlightCommand
{
    public override string ID => "kill";
    public override string Usage => "kill";
    public override CommandType type => CommandType.Cheat;
    public override bool Execute(string[] args)
    {
        if (!args.IsBetween(0,0)) return SendNoArguments();
        if (!inGame) return SendLoadASaveFirst();
        
        Camera cam = MiscEUtil.GetActiveCamera(); if (!cam) return SendNoCamera();
        GameObject gameObject = null;
        if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hit,Mathf.Infinity,MiscEUtil.defaultMask)) gameObject = hit.collider.gameObject;
        else return SendNotLookingAtAnything();
        if (gameObject != null)
            if (Kill(gameObject)) { SendMessage(Tr("cmd.kill.success")); return true; }

        return SendNotLookingAtValidObject();

    }

    bool Kill(GameObject gameObject)
    {
        bool didAThing = false;
        if (gameObject.GetComponentInParent<Gadget>())
        {
            gameObject.GetComponentInParent<Gadget>().DestroyGadget();
            didAThing = true;
        }
        else if (gameObject.GetComponentInParent<ComponentAcqDrone>())
        {
            gameObject.GetComponentInParent<ComponentAcqDrone>().DeSpawn();
            didAThing = true;
        }
        else if (gameObject.GetComponentInParent<TarrGrowthController>())
        {
            didAThing = KillGrowth(gameObject.GetComponentInParent<TarrGrowthController>());
        }
        else if (gameObject.GetComponent<Identifiable>())
        {
            DeathHandler.Kill(gameObject, killDamage);
            didAThing = true;
        }
        else if (gameObject.GetComponent<GordoEat>())
        {
            GordoEat gordoEat = gameObject.GetComponent<GordoEat>();
            if (gordoEat.isActiveAndEnabled && gordoEat.CanEat())
                try
                {
                    gordoEat.ImmediateReachedTarget();
                    didAThing = true;
                }catch { }

        }
        else if (gameObject.GetComponentInParent<LandPlot>())
        {
            gameObject.GetComponentInParent<LandPlotLocation>().Replace(gameObject.GetComponentInParent<LandPlot>(), gameContext.LookupDirector.GetPlotPrefab(LandPlot.Id.EMPTY));
            didAThing = true;
        }
        return didAThing;
    }

    internal static bool KillGrowth(TarrGrowthController growth)
    {
        if (!growth || !growth.gameObject.scene.IsValid() || !growth.gameObject.activeInHierarchy) return false;

        ForgetGrowth(growth);

        if (!growth._cellDirector || !BossFightController.Instance)
        {
            Object.Destroy(growth.gameObject);
            return true;
        }

        if (growth._eatenCount <= 0) return true;

        growth.SetEatenCount(0);
        if (growth._grapple) growth._grapple.ForceBreak();
        growth.StartCoroutine(growth.ReachedTarget(false));
        return true;
    }

    internal static void ForgetGrowth(TarrGrowthController growth)
    {
        if (!growth || !sceneContext || sceneContext.GameModel == null) return;

        IdentifiableModel saved = null;
        foreach (var entry in sceneContext.GameModel.identifiables)
        {
            var body = entry.Value?.TryCast<ActorModel>()?.transform;
            if (!body || body.Pointer != growth.transform.Pointer) continue;

            saved = entry.Value;
            break;
        }

        if (saved != null) sceneContext.GameModel.DestroyIdentifiableModel(saved);
    }
}