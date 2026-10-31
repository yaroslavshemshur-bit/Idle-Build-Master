// Compilation-only authoring metadata. No Unity lifecycle or gameplay emulation.
namespace UnityEngine;
public class ScriptableObject { public string name = "Headless authored asset"; }
public sealed class SerializeField : Attribute { }
public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string text) { } }
public sealed class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
public sealed class CreateAssetMenuAttribute : Attribute
{ public string fileName; public string menuName; }
