using UnityEngine;
using Oculus.Interaction;

[RequireComponent(typeof(AudioSource))]
public class GrabSound : MonoBehaviour
{
    public AudioClip grabClip;
    public AudioClip releaseClip;
    [Range(0f, 1f)] public float volume = 0.7f;

    AudioSource src;
    Grabbable grabbable;
    bool held;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        grabbable = GetComponentInChildren<Grabbable>();
    }

    void OnEnable()  { if (grabbable) grabbable.WhenPointerEventRaised += OnPointer; }
    void OnDisable() { if (grabbable) grabbable.WhenPointerEventRaised -= OnPointer; }

    void OnPointer(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select && !held)
        {
            held = true;
            if (grabClip) src.PlayOneShot(grabClip, volume);
        }
        else if ((evt.Type == PointerEventType.Unselect || evt.Type == PointerEventType.Cancel) && held)
        {
            held = false;
            if (releaseClip) src.PlayOneShot(releaseClip, volume);
        }
    }
}