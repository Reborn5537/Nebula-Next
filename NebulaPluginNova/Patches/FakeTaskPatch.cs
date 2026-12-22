using TMPro;

namespace Nebula.Patches;

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcCompleteTask))]
public static class FakeTaskRpcCompleteTaskPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] uint idx)
    {
        if (!__instance.AmOwner) return true;
        var localPlayer = GamePlayer.LocalPlayer;
        if (localPlayer == null || localPlayer.Role.HaveNormalTask) return true;

        var task = __instance.myTasks.Find((Il2CppSystem.Predicate<PlayerTask>)(t => t.Id == idx));
        if (task.AsBoolFast()) task.Complete();
        return false;
    }
}

[HarmonyPatch(typeof(NormalPlayerTask), nameof(NormalPlayerTask.NextStep))]
public static class FakeTaskNextStepPatch
{
    static internal bool IsCompletingFakeTask { get; private set; } = false;

    public static void Prefix()
    {
        var localPlayer = GamePlayer.LocalPlayer;
        IsCompletingFakeTask = localPlayer != null && !localPlayer.Role.HaveNormalTask;
    }

    public static void Postfix() => IsCompletingFakeTask = false;
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.ShowTaskComplete))]
public static class FakeTaskShowTaskCompletePatch
{
    public static void Prefix(HudManager __instance)
    {
        var overlay = __instance.TaskCompleteOverlay;
        if (!overlay.AsBoolFast()) return;

        var translator = overlay.GetComponentInChildren<TextTranslatorTMP>(true);
        if (translator.AsBoolFast()) translator.enabled = false;

        var text = overlay.GetComponentInChildren<TextMeshPro>(true);
        if (!text.AsBoolFast()) return;
        originalColor ??= text.color;
        colorAnimation++;

        if (FakeTaskNextStepPatch.IsCompletingFakeTask)
        {
            text.text = Language.Translate("ui.task.fakeTaskComplete");
            text.color = originalColor.Value;
            __instance.StartCoroutine(CoTurnRed(text, colorAnimation).WrapToIl2Cpp());
        }
        else
        {
            text.color = originalColor.Value;
            if (translator.AsBoolFast()) translator.ResetText();
        }
    }

    static private Color? originalColor = null;
    static private int colorAnimation = 0;
    private const float TurnRedDelay = 0.4f;
    private const float TurnRedDuration = 0.6f;

    static private IEnumerator CoTurnRed(TextMeshPro text, int animation)
    {
        var from = originalColor!.Value;
        var to = Color.red;
        float t = -TurnRedDelay;
        while (t < TurnRedDuration)
        {
            if (animation != colorAnimation || !text.AsBoolFast()) yield break;
            t += Time.deltaTime;
            float p = Mathn.Clamp01(t / TurnRedDuration);
            text.color = new(from.r + (to.r - from.r) * p, from.g + (to.g - from.g) * p, from.b + (to.b - from.b) * p, from.a);
            yield return null;
        }
    }
}
