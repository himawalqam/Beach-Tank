using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Control Layout Defaults")]
public sealed class BeachControlDefaults : ScriptableObject
{
    public BeachControlPose[] poses;
    public string[] titles;
    public float[] sizes;
}
