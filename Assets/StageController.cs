using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public class StageController : MonoBehaviour
{
    [Tooltip("Number keys select these prefabs in order: 1, 2, 3, and so on.")]
    [SerializeField] private GameObject[] vehicles = new GameObject[0];
    [SerializeField, Min(0)] private int startingVehicleIndex;

    [Header("Vehicle Transformation")]
    [FormerlySerializedAs("paperTransformation")]
    [SerializeField] private bool animateTransformations = true;
    [Tooltip("Fallback effect before a player chooses a style in the garage. Leave empty for the built-in default.")]
    [SerializeField] private VehicleTransition transitionPrefab;

    private LevelSceneManager sceneManager;
    private TerrainWorkshop workshop;
    private Vehicle currentVehicle;
    private int currentVehicleIndex = -1;
    private GameObject[] runSlots = Array.Empty<GameObject>();
    private IReadOnlyDictionary<Enum, KeyCode>[] slotBindings;
    private float[] slotDurability = Array.Empty<float>();
    private float nextForcedShiftAttempt;
    private VehicleTransition activeTransition;
    private Coroutine transitionRoutine;
    private int transitionSourceIndex = -1;

    public Vehicle CurrentVehicle => currentVehicle;
    internal bool CanUseVehicleEffects => CanDrive && activeTransition == null;
    internal bool VehicleEffectsPaused => sceneManager != null && sceneManager.IsPaused;

    private void Awake()
    {
        var wind = GetComponent<VehicleWindEffects>();
        if (wind == null) wind = gameObject.AddComponent<VehicleWindEffects>();
        wind.Configure(this, ProjectAssets.Current.AirborneWind);
    }
    // Animated shifts keep the outgoing vehicle's physics until the handoff.
    internal Vehicle PhysicsVehicle => activeTransition != null && activeTransition.SourceVehicle != null
        ? activeTransition.SourceVehicle : currentVehicle;
    public int CurrentVehicleIndex => currentVehicleIndex;
    public IReadOnlyList<GameObject> AvailableVehicles => vehicles;
    public VehicleTransition SelectedTransitionPrefab => VehicleTransitionSelection.LoadSelected(transitionPrefab);
    public IReadOnlyList<GameObject> RunSlots => runSlots;
    public string StatusMessage { get; private set; }
    private float messageUntil;
    public string VisibleMessage => Time.unscaledTime < messageUntil ? StatusMessage : "";

    private void ShowMessage(string message)
    {
        StatusMessage = message;
        messageUntil = Time.unscaledTime + 3f;
    }

    public float GetSlotDurability(int index)
    {
        if (index < 0 || index >= slotDurability.Length) return 0f;
        return index == currentVehicleIndex && currentVehicle != null ? currentVehicle.Durability : slotDurability[index];
    }

    public bool IsSlotAvailable(int index) => index >= 0 && index < runSlots.Length && runSlots[index] != null && GetSlotDurability(index) > 0f;

    public bool Initialize(LevelSceneManager manager)
    {
        workshop = null;
        sceneManager = manager;
        return sceneManager != null;
    }

    public void Initialize(TerrainWorkshop owner) { sceneManager = null; workshop = owner; }
    private bool CanDrive => sceneManager != null ? sceneManager.isActiveAndEnabled && sceneManager.IsRunning && !sceneManager.IsPaused
        : workshop != null && workshop.isActiveAndEnabled && workshop.Ready && !workshop.TestFailed;

    public void SetLoadout(GameObject[] slots, IReadOnlyDictionary<Enum, KeyCode>[] bindings)
    {
        ClearVehicle();
        int count = slots != null ? slots.Length : 0;
        // The workshop's list is a test catalog, not a level loadout.
        if (workshop == null) count = Mathf.Min(count, Level.MaxVehicleSlots);
        runSlots = new GameObject[count];
        if (count > 0) Array.Copy(slots, runSlots, count);
        slotBindings = bindings;
        slotDurability = new float[runSlots.Length];
        for (int i = 0; i < runSlots.Length; i++)
        {
            Vehicle prototype = runSlots[i] != null ? runSlots[i].GetComponent<Vehicle>() : null;
            slotDurability[i] = prototype != null ? prototype.MaxDurability : 0f;
        }
        nextForcedShiftAttempt = 0f;
        StatusMessage = "";
        messageUntil = 0f;
    }

    public bool SpawnStartingVehicle()
    {
        if (startingVehicleIndex >= 0 && startingVehicleIndex < runSlots.Length && runSlots[startingVehicleIndex] != null)
            return SelectVehicle(startingVehicleIndex);
        for (int i = 0; i < runSlots.Length; i++)
            if (runSlots[i] != null)
                return SelectVehicle(i);
        return false;
    }

    public void ClearVehicle()
    {
        CancelTransition();
        if (currentVehicle != null)
        {
            currentVehicle.ControlsEnabled = false;
            currentVehicle.gameObject.SetActive(false);
            Destroy(currentVehicle.gameObject);
        }
        currentVehicle = null;
        currentVehicleIndex = -1;
    }

    private void Update()
    {
        if (CanDrive && sceneManager != null && activeTransition == null && currentVehicle != null)
        {
            currentVehicle.TickDurability(Time.deltaTime);
            slotDurability[currentVehicleIndex] = currentVehicle.Durability;
            if (currentVehicle.IsDepleted)
            {
                currentVehicle.ControlsEnabled = false;
                if (Time.unscaledTime >= nextForcedShiftAttempt) ForceAvailableVehicle();
                return;
            }
        }
        if (!CanDrive || (workshop != null && workshop.EditingFields))
            return;

        for (int i = 0; i < runSlots.Length && i < 10; i++)
        {
            KeyCode number = i == 9 ? KeyCode.Alpha0 : (KeyCode)((int)KeyCode.Alpha1 + i);
            KeyCode keypad = i == 9 ? KeyCode.Keypad0 : (KeyCode)((int)KeyCode.Keypad1 + i);
            if (Input.GetKeyDown(number) || Input.GetKeyDown(keypad))
            {
                SelectVehicle(i);
                break;
            }
        }
    }

    private void ForceAvailableVehicle()
    {
        nextForcedShiftAttempt = Time.unscaledTime + 0.5f;
        bool hasDurability = false;
        for (int offset = 1; offset < runSlots.Length; offset++)
        {
            int index = (currentVehicleIndex + offset) % runSlots.Length;
            if (!IsSlotAvailable(index)) continue;
            hasDurability = true;
            if (SelectVehicle(index)) { nextForcedShiftAttempt = 0f; return; }
        }
        if (currentVehicle != null && currentVehicle.IsDepleted) currentVehicle.ControlsEnabled = false;
        if (!hasDurability) sceneManager.GameOver();
        else ShowMessage("Can't transform: no room for the available vehicle.");
    }

    public bool RecoverVehicle()
    {
        if (!CanDrive || currentVehicle == null || currentVehicle.Body == null || currentVehicle.IsDepleted) return false;
        if (activeTransition != null)
        {
            ShowMessage("Finish transforming before recovering.");
            return false;
        }
        Vehicle previous = currentVehicle;
        Vector2 position = previous.Body.position;
        GameObject prefab = runSlots[currentVehicleIndex];
        var replacement = Instantiate(prefab, (Vector3)position, prefab.transform.rotation).GetComponent<Vehicle>();
        replacement.ControlsEnabled = false;
        replacement.SetDurability(previous.Durability);
        replacement.SetInputBindings(slotBindings != null && currentVehicleIndex < slotBindings.Length ? slotBindings[currentVehicleIndex] : null);
        var bodies = replacement.GetComponentsInChildren<Rigidbody2D>();
        var interpolation = new RigidbodyInterpolation2D[bodies.Length];
        for (int i = 0; i < bodies.Length; i++)
        {
            interpolation[i] = bodies[i].interpolation;
            bodies[i].interpolation = RigidbodyInterpolation2D.None;
            bodies[i].collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        // The chassis can be kilometres from its prefab root. Recover around
        // its physics position, rebuilding the suspension at its authored pose.
        replacement.transform.position += (Vector3)position - replacement.Body.transform.position;
        Physics2D.SyncTransforms();
        var placement = new VehicleTransitionPlacement(previous, replacement, VehicleTransitionPlacement.VisualBounds(replacement));
        if (!placement.FindRecovery(position, out Vector2 clear))
        {
            replacement.gameObject.SetActive(false);
            Destroy(replacement.gameObject);
            ShowMessage("Can't recover: no clear space nearby.");
            return false;
        }
        replacement.transform.position += (Vector3)(clear - replacement.Body.position);
        Physics2D.SyncTransforms();
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].linearVelocity = Vector2.zero;
            bodies[i].angularVelocity = 0f;
            bodies[i].interpolation = interpolation[i];
        }
        previous.ControlsEnabled = false;
        previous.gameObject.SetActive(false);
        Destroy(previous.gameObject);
        currentVehicle = replacement;
        slotDurability[currentVehicleIndex] = replacement.Durability;
        TrackDurability(replacement, currentVehicleIndex);
        if (sceneManager != null) sceneManager.SetActiveVehicle(replacement, true);
        else workshop.SetActiveVehicle(replacement, true);
        ShowMessage("Vehicle recovered.");
        return true;
    }

    public bool SelectVehicle(int index)
    {
        if (!CanDrive || activeTransition != null)
            return false;

        EnsureWorkshopVehicles();
        if (currentVehicle != null && index == currentVehicleIndex)
            return !currentVehicle.IsDepleted;

        if (index < 0 || index >= runSlots.Length || runSlots[index] == null)
            return false;
        if (!IsSlotAvailable(index))
        {
            ShowMessage("This vehicle has no durability left.");
            return false;
        }

        GameObject prefab = runSlots[index];
        Vehicle prefabVehicle = prefab.GetComponent<Vehicle>();
        if (prefabVehicle == null || prefabVehicle.Body == null || !prefab.activeSelf || !prefabVehicle.enabled)
        {
            Debug.LogError("Each vehicle prefab needs an enabled Vehicle component and an assigned Body.", prefab);
            return false;
        }

        Vector3 spawn = sceneManager != null ? sceneManager.SpawnPosition : workshop.SpawnPosition;
        GameObject replacementObject = Instantiate(prefab, spawn, prefab.transform.rotation);
        Vehicle replacement = replacementObject.GetComponent<Vehicle>();
        foreach (var part in replacement.GetComponentsInChildren<Rigidbody2D>())
            part.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        replacement.SetDurability(slotDurability[index]);
        TrackDurability(replacement, index);
        replacement.SetInputBindings(slotBindings != null && index < slotBindings.Length ? slotBindings[index] : null);
        Vehicle previous = currentVehicle;
        if (previous != null)
        {
            // The root stays at spawn while the chassis and wheels move independently.
            // Align the new chassis, moving its entire suspension along with it.
            float angle = previous.Body.rotation - replacement.Body.transform.eulerAngles.z;
            replacement.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward) * replacement.transform.rotation;
            Vector3 position = previous.Body.transform.position;
            position.x = previous.Body.position.x;
            position.y = previous.Body.position.y;
            replacement.transform.position += position - replacement.Body.transform.position;
        }

        Physics2D.SyncTransforms();
        Bounds replacementBounds = VehicleTransitionPlacement.VisualBounds(replacement);
        VehicleTransitionPlacement placement = previous != null ? new VehicleTransitionPlacement(previous, replacement, replacementBounds) : null;
        if (placement != null && !placement.CanFitAtSource(Quaternion.Euler(0, 0, previous.Body.rotation), replacementBounds.center))
        {
            replacementObject.SetActive(false);
            Destroy(replacementObject);
            ShowMessage("Selected vehicle Too Big");
            return false;
        }
        if (previous != null)
        {
            slotDurability[currentVehicleIndex] = previous.Durability;
            replacement.CopyMotionFrom(previous);
        }

        if (previous != null && animateTransformations)
        {
            VehicleTransition effectPrefab = SelectedTransitionPrefab;
            if (effectPrefab != null)
            {
                activeTransition = Instantiate(effectPrefab);
                if (!activeTransition.Begin(previous, replacement))
                {
                    activeTransition = null;
                    ShowMessage("Can't transform: the selected vehicle doesn't fit here.");
                    return false;
                }
                transitionSourceIndex = currentVehicleIndex;
            }
        }

        if (previous != null && activeTransition == null)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, previous.Body.rotation);
            Bounds bounds = replacementBounds;
            Vector3 center = (Vector3)previous.Body.position + rotation * bounds.center;
            if (!placement.Find(center, rotation, bounds.center, 0.05f, 10f, 3f, previous.Body.position.x, out Vector3 clear))
            {
                replacementObject.SetActive(false);
                Destroy(replacementObject);
                ShowMessage("Can't transform: the selected vehicle doesn't fit here.");
                return false;
            }
            replacement.transform.position += clear - center;
            Physics2D.SyncTransforms();
        }

        currentVehicle = replacement;
        currentVehicleIndex = index;
        if (sceneManager != null) sceneManager.SetActiveVehicle(replacement, previous == null);
        else workshop.SetActiveVehicle(replacement, previous == null);

        if (activeTransition != null)
        {
            replacement.ControlsEnabled = false;
            transitionRoutine = StartCoroutine(AnimateTransition());
        }

        if (previous != null && activeTransition == null)
        {
            // Stop collisions immediately; Destroy completes at the end of the frame.
            previous.gameObject.SetActive(false);
            Destroy(previous.gameObject);
        }

        return true;
    }

    private void EnsureWorkshopVehicles()
    {
        if (workshop == null || workshop.TestVehicles.Count <= runSlots.Length) return;
        // Append test vehicles without respawning the current vehicle or
        // resetting existing durability in a running workshop session.
        int previousCount = runSlots.Length;
        Array.Resize(ref runSlots, workshop.TestVehicles.Count);
        Array.Resize(ref slotDurability, runSlots.Length);
        for (int i = previousCount; i < runSlots.Length; i++)
        {
            runSlots[i] = workshop.TestVehicles[i];
            Vehicle prototype = runSlots[i] != null ? runSlots[i].GetComponent<Vehicle>() : null;
            slotDurability[i] = prototype != null ? prototype.MaxDurability : 0f;
        }
    }

    private void TrackDurability(Vehicle vehicle, int slot)
    {
        // Save costs and damage immediately, including hits on the outgoing
        // physical vehicle while a transformation is playing.
        vehicle.DurabilityChanged += remaining => slotDurability[slot] = remaining;
    }

    private System.Collections.IEnumerator AnimateTransition()
    {
        VehicleTransition effect = activeTransition;
        yield return effect.Play();
        if (activeTransition != effect) yield break;
        RestoreRejectedTarget(effect);
        activeTransition = null;
        transitionRoutine = null;
        if (currentVehicle != null) currentVehicle.ControlsEnabled = CanDrive && !currentVehicle.IsDepleted;
    }

    private void CancelTransition()
    {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = null;
        if (activeTransition != null)
        {
            activeTransition.Cancel();
            RestoreRejectedTarget(activeTransition);
        }
        activeTransition = null;
    }

    private void RestoreRejectedTarget(VehicleTransition effect)
    {
        if (!effect.TargetRejected || effect.SourceVehicle == null) return;
        ShowMessage("Can't transform: the selected vehicle doesn't fit here.");
        currentVehicle = effect.SourceVehicle;
        currentVehicleIndex = transitionSourceIndex;
        if (sceneManager != null) sceneManager.SetActiveVehicle(currentVehicle, false);
        else if (workshop != null) workshop.SetActiveVehicle(currentVehicle, false);
    }

    internal bool IsTransitionSource(Vehicle source) => activeTransition != null && activeTransition.SourceVehicle == source;
    internal void FinishTransformation() => CancelTransition();

    private void OnDisable() => CancelTransition();
}
