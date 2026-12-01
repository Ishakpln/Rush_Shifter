using UnityEngine;
using UnityEngine.SceneManagement;

// A weapon one-shot owns its lifetime independently of the projectile/flash.
// Only the falling whistle follows a projectile and stops when it is gone.
public sealed class WarheadSound : MonoBehaviour
{
    private AudioSource source;
    private Transform follow;
    private bool followsProjectile, paused;
    private float volume, nearDistance, farDistance, remaining;
    private int startedFrame;
    private static AudioListener listener;

    public static WarheadSound Play(AudioClip clip, float volume, Vector3 point, Scene scene,
        float nearDistance, float farDistance, Transform follow = null)
    {
        if (clip == null || volume <= 0f) return null;
        var host = new GameObject("Weapon sound - " + clip.name);
        SceneManager.MoveGameObjectToScene(host, scene);
        host.transform.position = point;
        var sound = host.AddComponent<WarheadSound>();
        sound.follow = follow; sound.followsProjectile = follow != null;
        sound.volume = Mathf.Clamp01(volume);
        sound.nearDistance = Mathf.Max(0f, nearDistance);
        sound.farDistance = Mathf.Max(sound.nearDistance + .01f, farDistance);
        sound.remaining = clip.length; sound.startedFrame = Time.frameCount;
        sound.source = host.AddComponent<AudioSource>();
        sound.source.playOnAwake = false; sound.source.loop = false;
        sound.source.clip = clip; sound.source.pitch = 1f;
        sound.source.spatialBlend = 0f; sound.source.dopplerLevel = 0f;
        sound.source.bypassReverbZones = true;
        sound.RefreshVolume();
        sound.source.Play();
        if (Time.timeScale <= 0f) { sound.source.Pause(); sound.paused = true; }
        return sound;
    }

    private void Update()
    {
        if (source == null) { Destroy(gameObject); return; }
        if (followsProjectile)
        {
            if (follow == null || !follow.gameObject.activeInHierarchy) { Stop(); return; }
            transform.position = follow.position;
        }
        bool shouldPause = Time.timeScale <= 0f;
        if (shouldPause != paused)
        {
            if (shouldPause) source.Pause(); else source.UnPause();
            paused = shouldPause;
        }
        RefreshVolume();
        // One-shots run at their original pitch in slow motion, but pause with
        // gameplay. Keep them alive through both kinds of audio pause.
        if (paused || AudioListener.pause || Time.frameCount == startedFrame) return;
        remaining -= Time.unscaledDeltaTime;
        if (remaining <= 0f) Stop();
    }

    private void RefreshVolume()
    {
        if (listener == null || !listener.isActiveAndEnabled)
            listener = FindFirstObjectByType<AudioListener>();
        float gain = listener != null && listener.isActiveAndEnabled
            ? 1f - Mathf.InverseLerp(nearDistance, farDistance,
                Vector2.Distance(transform.position, listener.transform.position)) : 0f;
        source.volume = volume * gain;
    }

    public void Stop()
    {
        if (source != null) source.Stop();
        Destroy(gameObject);
    }
}
