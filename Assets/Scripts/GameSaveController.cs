using UnityEngine;

// (Menü kayıt yöneticisi) bir Manager objesine atanır.
// Menü açılınca kayıtlı skier'ı SkiRaceData'ya yükler.
// Test için: Inspector'da bu bileşenin ⋮ menüsünden "Kaydı Sil" ile Continue'u tekrar kapatabilirsin.
public class GameSaveController : MonoBehaviour
{
    private void Awake()
    {
        SkiRaceData.SelectedSkierIndex = GameSaveSystem.LastSkierIndex;
    }

    [ContextMenu("Kaydı Sil (Continue kapanır)")]
    private void DeleteSave()
    {
        GameSaveSystem.DeleteProgress();
        Debug.Log("Oyun kaydı silindi.");
    }
}