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
        Master = 4,
        CustomA = 5,
        CustomB = 6,
        CustomC = 7
    }

    public enum RhythmNoteType
    {
        Tap = 0,
        Critical = 1,
        Long = 2,
        LongStart = 2,
        LongMid = 3,
        LongEnd = 4,
        LongEndCritical = 5
    }

    [Serializable]
    public class RhythmNoteData
    {
        public int type;
        public int hand; // 0 = Left (Cyan), 1 = Right (Yellow)
        public int longId;
        public float beat;
        public float time;
        public float endTime;
        public int gx;
        public int gy;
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
        public float beatOffset;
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
