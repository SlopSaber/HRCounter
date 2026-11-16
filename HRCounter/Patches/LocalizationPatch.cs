namespace HRCounter.Patches;

internal static class LocalizationPatch
{
    public static void Patch() => Legato.LocalizationSupport.LocalizationResource.Patch(
        "HRCounter.Resources.Localization.csv", "com.github.qe201020335.HRCounter.LocalizationPatch");
}
