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
    [Tooltip("An effect prefab with a VehicleTransition component. Leave empty to use the built-in default.")]
    [SerializeField] private VehicleTransition transitionPrefab;
    [SerializeField, Range(0.2f, 8f)] private float transformationDuration = 3.5f;

    private LevelSceneManager sceneManager;
    private TerrainWorkshop workshop;
    private Vehicle currentVehicle;
    private int currentVehicleIndex = -1;
    private GameObject[] runSlots = Array.Empty<GameObject>();
    private IReadOnlyDictionary<Enum, KeyCode>[] slotBindings;
    private VehicleTransition activeTransition;
    private Coroutine transitionRoutine;
    private int transitionSourceIndex = -1;

    public Vehicle CurrentVehicle => currentVehicle;
    public int CurrentVehicleIndex => currentVehicleIndex;
    public IReadOnlyList<GameObject> AvailableVehicles => vehicles;
    public IReadOnlyList<GameObject> RunSlots => runSlots;

    public bool Initialize(LevelSceneManager manager)
    {
        workshop = null;
        sceneManager = manager;
        return sceneManager != null;
    }

    public void Initialize(TerrainWorkshop owner) { sceneManager = null; workshop = owner; }
    private bool CanDrive => sceneManager != null ? sceneManager.isActiveAndEnabled && sceneManager.IsRunning
        : workshop != null && workshop.isActiveAndEnabled && workshop.Ready;

    public void SetLoadout(GameObject[] slots, IReadOnlyDictionary<Enum, KeyCode>[] bindings)
    {
        ClearVehicle();
        runSlots = slots != null ? (GameObject[])slots.Clone() : Array.Empty<GameObject>();
        slotBindings = bindings;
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
        if (!CanDrive || (workshop != null && workshop.EditingFields))
            return;

        for (int i = 0; i < Mathf.Min(runSlots.Length, 9); i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i)))
            {
                SelectVehicle(i);
                break;
            }
        }
    }

    public bool SelectVehicle(int index)
    {
        if (!CanDrive || activeTransition != null)
            return false;

        if (currentVehicle != null && index == currentVehicleIndex)
            return true;

        if (index < 0 || index >= runSlots.Length || runSlots[index] == null)
            return false;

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
        if (previous != null)
            replacement.CopyMotionFrom(previous);

        if (previous != null && animateTransformations)
        {
            VehicleTransition effectPrefab = transitionPrefab;
            if (effectPrefab == null)
            {
                GameObject defaultEffect = Resources.Load<GameObject>("VehicleTransitions/Default");
                if (defaultEffect != null) effectPrefab = defaultEffect.GetComponent<VehicleTransition>();
            }
            if (effectPrefab != null)
            {
                activeTransition = Instantiate(effectPrefab);
                if (!activeTransition.Begin(previous, replacement))
                {
                    activeTransition = null;
                    return false;
                }
                transitionSourceIndex = currentVehicleIndex;
            }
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

    private System.Collections.IEnumerator AnimateTransition()
    {
        VehicleTransition effect = activeTransition;
        yield return effect.Play(transformationDuration);
        if (activeTransition != effect) yield break;
        RestoreRejectedTarget(effect);
        activeTransition = null;
        transitionRoutine = null;
        if (currentVehicle != null) currentVehicle.ControlsEnabled = CanDrive;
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
        currentVehicle = effect.SourceVehicle;
        currentVehicleIndex = transitionSourceIndex;
        if (sceneManager != null) sceneManager.SetActiveVehicle(currentVehicle, false);
        else if (workshop != null) workshop.SetActiveVehicle(currentVehicle, false);
    }

    internal bool IsTransitionSource(Vehicle source) => activeTransition != null && activeTransition.SourceVehicle == source;
    internal void FinishTransformation() => CancelTransition();

    private void OnDisable() => CancelTransition();
}
