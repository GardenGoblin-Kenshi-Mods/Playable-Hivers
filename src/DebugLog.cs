using Meitou.Modding;

namespace PlayableHivers;

static class DebugLog
{
    public static Action<string> Of(ModContext context) => Environment.GetEnvironmentVariable("MEITOU_PLAYABLE_HIVERS_DEBUG") == "1"
        ? context.Log
        : static _ => { };
}
