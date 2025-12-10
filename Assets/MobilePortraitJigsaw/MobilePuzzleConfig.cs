using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Mobile Jigsaw/Puzzle Config", fileName = "MobilePuzzleConfig")]
public class MobilePuzzleConfig : ScriptableObject
{
    [System.Serializable]
    public class PuzzleEntry
    {
        public string id;
        public Texture2D image;
        [Min(2)] public int columns = 3;
        [Min(2)] public int rows = 4;
        [Range(0.2f, 3f)] public float imageScale = 1f;
        public bool allowRotation;
    }

    [Header("Puzzle Set")]
    public List<PuzzleEntry> puzzles = new List<PuzzleEntry>();

    [Header("Piece Shape")]
    [Tooltip("Mask used to build interlocking edges. Provide your own; the kit subElement texture also works.")]
    public Texture2D subElementMask;
    public int elementBaseSize = 200;
    public int pixelsPerUnit = 150;

    [Header("Visuals")]
    public Material pieceMaterial;
    public Material assembledMaterial;
    public bool useShadows = true;
    public Vector3 shadowOffset = new Vector3(0.06f, -0.06f, 0f);
    public Color shadowColor = new Color(0f, 0f, 0f, 0.35f);
}
