using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public abstract class Vehicle : MonoBehaviour
{
    public readonly struct ActionDefinition
    {
        public Enum Id { get; }
        public string Name => Id.ToString();
        public KeyCode DefaultKey { get; }

        public ActionDefinition(Enum id, KeyCode defaultKey)
        {
            Id = id;
            DefaultKey = defaultKey;
        }
    }

    [SerializeField] protected float maxUsability;
    protected float usability;

    [SerializeField] protected float health = 100f;
    [FormerlySerializedAs("displayName")]
    [Tooltip("Name shown in the garage, configuration and vehicle controls.")]
    [SerializeField] private string vehicleName;
    [Tooltip("Complete vehicle image for menus and icons. Until assigned, the chassis sprite is used.")]
    [SerializeField] private Sprite previewSprite;

    private readonly Dictionary<Enum, KeyCode> inputBindings = new Dictionary<Enum, KeyCode>();

    public abstract Rigidbody2D Body { get; }
    public abstract IReadOnlyList<ActionDefinition> AvailableActions { get; }
    public bool ControlsEnabled { get; set; } = true;
    public bool IsTransforming { get; internal set; }
    public string DisplayName => string.IsNullOrWhiteSpace(vehicleName)
        ? name.Replace("(Clone)", "").Trim() : vehicleName;
    public Sprite PreviewSprite
    {
        get
        {
            if (previewSprite != null)
                return previewSprite;
            SpriteRenderer chassis = Body != null ? Body.GetComponent<SpriteRenderer>() : null;
            return chassis != null ? chassis.sprite : null;
        }
    }

    public KeyCode GetBinding(Enum action)
    {
        if (inputBindings.TryGetValue(action, out KeyCode key))
            return key;
        foreach (ActionDefinition definition in AvailableActions)
            if (definition.Id.Equals(action))
                return definition.DefaultKey;
        return KeyCode.None;
    }

    public void SetInputBindings(IReadOnlyDictionary<Enum, KeyCode> bindings)
    {
        inputBindings.Clear();
        if (bindings == null)
            return;
        foreach (ActionDefinition definition in AvailableActions)
            if (bindings.TryGetValue(definition.Id, out KeyCode key))
                inputBindings[definition.Id] = key;
    }

    protected bool IsActionHeld(Enum action)
    {
        KeyCode key = GetBinding(action);
        return ControlsEnabled && key != KeyCode.None && Input.GetKey(key);
    }

    protected static ActionDefinition[] ActionsFromEnum<T>(Func<T, KeyCode> defaultKey) where T : struct, Enum
    {
        T[] values = (T[])Enum.GetValues(typeof(T));
        var definitions = new ActionDefinition[values.Length];
        for (int i = 0; i < values.Length; i++)
            definitions[i] = new ActionDefinition(values[i], defaultKey(values[i]));
        return definitions;
    }

    public virtual void CopyMotionFrom(Vehicle source)
    {
        if (Body == null || source == null || source.Body == null)
            return;
        foreach (Rigidbody2D part in GetComponentsInChildren<Rigidbody2D>())
        {
            part.linearVelocity = source.Body.GetPointVelocity(part.worldCenterOfMass);
            part.angularVelocity = source.Body.angularVelocity;
        }
        Body.linearVelocity = source.Body.linearVelocity;
    }

    protected void reduceUsability(float amount) {
        
        if (amount <= 0f)
            //immediately change to next car, if every car is also run out of usabilty, then game over. but dont implement this yet
            return;
        usability = Mathf.Max(0f, usability - amount);
    }
}
