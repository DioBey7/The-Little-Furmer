using UnityEngine;

/// <summary>Everything the story cutscenes need, in one Resources asset (no scene references).</summary>
[CreateAssetMenu(fileName = "LF_StoryAssets", menuName = "LittleFurmer/Story Assets")]
public class StoryAssets : ScriptableObject
{
    public GameObject grandpa;
    public Sprite portrait;
    public Sprite disc;   // round mask / plate for the portrait medallion
    public Sprite ring;   // its border

    [Header("Sounds")]
    public AudioClip voiceBlip;     // typewriter "talking" blip, pitched at random
    public AudioClip whoosh;        // letterbox / camera moves
    public AudioClip pop;           // grandpa appears, cards pop in
    public AudioClip footstep;      // soft steps while grandpa walks
    public AudioClip introJingle;   // cutscene starts
    public AudioClip proudJingle;   // "you're ready"
    public AudioClip nameJingle;    // farm named, celebration
    public AudioClip dice;          // random name
    public AudioClip irisClose;     // the storybook circle closes
    public AudioClip irisOpen;      // ...and opens on the next shot
    public AudioClip titleSting;    // chapter title sign
    public AudioClip sparkle;       // stars on the welcome sign
    public AudioClip hello;         // Grandpa waves
    public AudioClip music;         // gentle cutscene music (loops)

    [Header("Transitions")]
    public Material irisMaterial;   // LittleFurmer/UI Iris

    private static StoryAssets cached;
    public static StoryAssets Get()
    {
        if (cached == null) cached = Resources.Load<StoryAssets>("LF_StoryAssets");
        return cached;
    }
}
