using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Control Layout Defaults")]
public sealed class BeachControlDefaults : ScriptableObject
{
    public BeachControlPose[] poses;
    public string[] titles;
    public float[] sizes;
    public Vector2[] dimensions;
    public Vector3[] scales;

    public Vector2 SizeAt(int index) => dimensions != null && index < dimensions.Length && dimensions[index].x > 0 && dimensions[index].y > 0 ? dimensions[index] : Vector2.one * sizes[index];

    public Vector3 ScaleAt(int index) => scales != null && index < scales.Length && scales[index].x > 0 && scales[index].y > 0 ? scales[index] : Vector3.one;
}
