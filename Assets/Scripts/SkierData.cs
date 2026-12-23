using UnityEngine;

[CreateAssetMenu(fileName = "SkierData", menuName = "Ski System/SkierData")]
public class SkierData : ScriptableObject
{
    [Header("Kimlik & Görsel")]
    public string skierName = "Kayakçı";
    public Sprite icon;
    public GameObject prefab;

    [Header("Yarış İstatistikleri")]
    [Min(1f)] public float forwardSpeed = 18f;
    [Min(1f)] public float laneSwitchSpeed = 12f;
    [Min(1f)] public float jumpVelocity = 8.5f;
}
