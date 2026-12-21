using System;
using System.Globalization;
using UnityEngine;

namespace PhantomThief
{
    [Serializable]
    public sealed class Stage
    {
        public int id;
        public string location, line, action, nextLabel;
        public string[] a, b, c;
        public string hint, answer;

        public string Card(int row, int column)
        {
            switch (row)
            {
                case 0: return a[column];
                case 1: return b[column];
                case 2: return c[column];
                default: throw new ArgumentOutOfRangeException(nameof(row));
            }
        }
    }

    [Serializable]
    public sealed class StageBook
    {
        public Stage[] stages;

        public static Stage[] Parse(string json)
        {
            Stage[] data = JsonUtility.FromJson<StageBook>(json)?.stages;
            if (data == null || data.Length != 5)
                throw new FormatException("Stages.json에 다섯 단계가 필요합니다.");

            for (int index = 0; index < data.Length; index++)
            {
                Stage stage = data[index];
                if (stage == null || stage.id != index + 1 ||
                    string.IsNullOrWhiteSpace(stage.location) ||
                    string.IsNullOrWhiteSpace(stage.line) ||
                    string.IsNullOrWhiteSpace(stage.action) ||
                    (index < data.Length - 1 && string.IsNullOrWhiteSpace(stage.nextLabel)) ||
                    !IsPair(stage.a) || !IsPair(stage.b) || !IsPair(stage.c) ||
                    !IsRecord(stage.answer) || stage.hint?.Length != 1 ||
                    stage.hint[0] != stage.answer[3])
                {
                    throw new FormatException($"Stages.json의 {index + 1}단계 데이터를 확인하세요.");
                }
            }
            return data;
        }

        private static bool IsPair(string[] row) =>
            row?.Length == 2 && IsRecord(row[0]) && IsRecord(row[1]);

        private static bool IsRecord(string value) =>
            value?.Length == 4 &&
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
            number <= 8191;
    }
}
