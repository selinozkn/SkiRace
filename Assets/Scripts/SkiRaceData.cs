public static class SkiRaceData
{
    public static int SelectedSkierIndex = 0;

    // Geri sayım bitip herkes koşmaya başladı mı?
    public static bool RaceStarted = false;

    // Yarış tamamen bitti mi? (Game Over veya sonuç paneli açıldı) -> herkes durur
    public static bool RaceFinished = false;

    public static void ResetRace()
    {
        RaceStarted = false;
        RaceFinished = false;
    }
}