using System;
using System.Collections.Generic;

namespace DoubleMouse
{
    public enum RhythmDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
        Expert = 3,
        Master = 4
    }

    public enum RhythmNoteType
    {
        Tap = 0,
        Critical = 1,
        Long = 2
    }

    [Serializable]
    public class RhythmNoteData
    {
        public int type;
        public int hand; // 0 = Left (Cyan), 1 = Right (Yellow)
        public float time;
        public float endTime;
        public float x;
        public float y;
        public float midX;
        public float midY;
        public float endX;
        public float endY;
        public float[] pathX;
        public float[] pathY;
    }

    [Serializable]
    public class DifficultyChart
    {
        public string difficulty;
        public float approachTime;
        public float bpm;
        public List<RhythmNoteData> notes;
    }

    [Serializable]
    public class RhythmChartCollection
    {
        public string songTitle;
        public float duration;
        public List<DifficultyChart> difficulties;
    }

    public struct RhythmResultData
    {
        public RhythmDifficulty Difficulty;
        public int Score;
        public int MaxCombo;
        public int PerfectCount;
        public int GreatCount;
        public int GoodCount;
        public int MissCount;
        public int TotalNotes;
    }
}
