using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

[RequireComponent(typeof(AudioSource))]
public class StartupManager : MonoBehaviour
{
    [Header("Splash UI")]
    public CanvasGroup logoCanvas;
    public float fadeDuration = 1.2f;
    public float displayTime = 2.8f;
    public string mainSceneName = "ArenaScene";

    [Header("Oculus-Style Chime Settings")]
    public float chimeVolume = 0.45f;
    private float sampleRate;
    private float timeElapsed = 0f;
    private bool isPlayingChime = false;

    void Start()
    {
        sampleRate = AudioSettings.outputSampleRate;
        AudioSource audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D stereo headset audio
        audioSource.Play();

        StartCoroutine(PlayStartupSequence());
    }

    IEnumerator PlayStartupSequence()
    {
        logoCanvas.alpha = 0f;
        isPlayingChime = true;
        timeElapsed = 0f;

        // Fade In Gemini Logo
        for (float t = 0; t < fadeDuration; t += Time.deltaTime)
        {
            logoCanvas.alpha = Mathf.SmoothStep(0f, 1f, t / fadeDuration);
            yield return null;
        }
        logoCanvas.alpha = 1f;

        yield return new WaitForSeconds(displayTime);

        // Fade Out
        for (float t = 0; t < fadeDuration; t += Time.deltaTime)
        {
            logoCanvas.alpha = Mathf.SmoothStep(1f, 0f, t / fadeDuration);
            yield return null;
        }
        logoCanvas.alpha = 0f;
        isPlayingChime = false;

        SceneManager.LoadScene(mainSceneName);
    }

    // Procedurally generates a lush, warm major-9th VR boot chime
    void OnAudioFilterRead(float[] data, int channels)
    {
        if (!isPlayingChime) return;

        // Frequencies for a warm Cmaj9 futuristic chord (C4, G4, B4, D5, E5)
        float[] freqs = { 261.63f, 392.00f, 493.88f, 587.33f, 659.25f };
        float[] delays = { 0.0f, 0.08f, 0.16f, 0.24f, 0.32f };

        for (int i = 0; i < data.Length; i += channels)
        {
            timeElapsed += 1.0f / sampleRate;
            float sample = 0f;

            for (int n = 0; n < freqs.Length; n++)
            {
                float noteTime = timeElapsed - delays[n];
                if (noteTime > 0f)
                {
                    // Smooth attack and long ambient decay
                    float envelope = Mathf.Min(1f, noteTime * 8f) * Mathf.Exp(-noteTime * 1.4f);
                    // Blend fundamental sine with a soft octave harmonic
                    float wave = Mathf.Sin(2f * Mathf.PI * freqs[n] * noteTime) * 0.75f
                               + Mathf.Sin(2f * Mathf.PI * (freqs[n] * 2f) * noteTime) * 0.25f;
                    sample += wave * envelope;
                }
            }

            sample = (sample / freqs.Length) * chimeVolume;

            for (int c = 0; c < channels; c++)
            {
                // Slight stereo shimmer
                float pan = (c == 0) ? 0.95f : 1.05f;
                data[i + c] = Mathf.Clamp(sample * pan, -1f, 1f);
            }
        }
    }
}
