using Meitou.Modding;

namespace PlayableHivers;

static class DebugLog
{
    /// <summary>True when <c>MEITOU_PLAYABLE_HIVERS_DEBUG=1</c> is set in the process environment.</summary>
    public static bool IsEnabled => Environment.GetEnvironmentVariable("MEITOU_PLAYABLE_HIVERS_DEBUG") == "1";

    public static Action<string> Of(ModContext context) => IsEnabled
        ? context.Log
        : static _ => { };
}
