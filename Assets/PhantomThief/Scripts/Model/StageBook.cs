using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhantomThief
{
    [Serializable]
    public sealed class RecordCardData
    {
        public string id, info;
        public int[] marks;

        // Four independent printed groups, with the heaviest dot on the left.
        public bool HasDot(int group, int column) => (marks[group] & (8 >> column)) != 0;
    }

    [Serializable]
    public sealed class Evidence
    {
        public string id, kind, label, text;
        public int stage;
    }

    [Serializable]
    public sealed class SubmitRules
    {
        public int requiredRecords, requiredDigits, attempts;
        public bool requiresSourceRead;
    }

    [Serializable]
    public sealed class Stage
    {
        public int id;
        public string location, line, action, nextLabel, skill, mode, play;
        public string[] inspect, visible, notes, saveOnExit;
        public RecordCardData[] cards;
        public string[] correctCards;
        public string answer, solution;

        public RecordCardData Card(int row, int column) => cards[row * 2 + column];
    }

    [Serializable]
    public sealed class StageBook
    {
        public string version;
        public string[] roles, startingNotes;
        public int[] weights;
        public Stage[] stages;
        public Evidence[] sources;
        public SubmitRules submit;

        public Evidence Source(string id)
        {
            foreach (var source in sources)
                if (source.id == id) return source;
            throw new FormatException($"수첩 자료를 찾을 수 없습니다 ({id}).");
        }

        public static StageBook Parse(string json)
        {
            var book = JsonUtility.FromJson<StageBook>(json);
            if (book == null || book.version != "0.9" || book.stages?.Length != 5 ||
                book.roles?.Length != 3 || Array.Exists(book.roles, string.IsNullOrWhiteSpace) ||
                book.weights?.Length != 4 || book.weights[0] != 8 || book.weights[1] != 4 ||
                book.weights[2] != 2 || book.weights[3] != 1 ||
                book.submit == null || book.submit.requiredDigits != 4 || book.submit.requiredRecords != 3 ||
                book.submit.attempts != 3 || book.submit.requiresSourceRead)
                throw new FormatException("v0.9 스테이지 구성과 제출 규칙을 확인하세요.");

            for (int i = 0; i < book.stages.Length; i++)
                ValidateStage(book.stages[i], i + 1);
            book.ValidateSources();
            return book;
        }

        private static void ValidateStage(Stage stage, int number)
        {
            if (stage == null || stage.id != number || string.IsNullOrWhiteSpace(stage.location) ||
                string.IsNullOrWhiteSpace(stage.line) || string.IsNullOrWhiteSpace(stage.action) ||
                (number < 5 && string.IsNullOrWhiteSpace(stage.nextLabel)) ||
                stage.answer?.Length != 4 || !Array.TrueForAll(stage.answer.ToCharArray(), c => c >= '0' && c <= '9') ||
                stage.correctCards?.Length != 3 || stage.cards?.Length != 6 ||
                stage.inspect == null || stage.visible == null || stage.notes == null || stage.saveOnExit == null)
                throw new FormatException($"{number}단계 데이터를 확인하세요.");

            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 2; column++)
                {
                    var card = stage.Card(row, column);
                    string expected = $"{(char)('A' + row)}{column + 1}";
                    if (card == null || card.id != expected || string.IsNullOrWhiteSpace(card.info) ||
                        card.marks?.Length != 4 || Array.Exists(card.marks, value => value < 0 || value > 15))
                        throw new FormatException($"{number}단계 {expected}의 기록 또는 표식이 잘못되었습니다.");
                }
                if (stage.correctCards[row] != stage.Card(row, 0).id && stage.correctCards[row] != stage.Card(row, 1).id)
                    throw new FormatException($"{number}단계의 정답 기록을 확인하세요.");
            }
        }

        private void ValidateSources()
        {
            if (sources == null || startingNotes == null)
                throw new FormatException("수첩 자료가 누락되었습니다.");

            var ids = new HashSet<string>();
            foreach (var source in sources)
                if (source == null || string.IsNullOrWhiteSpace(source.id) || !ids.Add(source.id) ||
                    string.IsNullOrWhiteSpace(source.label) || string.IsNullOrWhiteSpace(source.text))
                    throw new FormatException("중복되거나 비어 있는 수첩 자료가 있습니다.");

            // Even a player who never inspects a location must have all required notes.
            var guaranteed = new HashSet<string>();
            foreach (string id in startingNotes)
                if (Source(id).kind != "brief" || Source(id).stage != 0 || !guaranteed.Add(id))
                    throw new FormatException($"잠입 전 수첩 자료를 확인하세요 ({id}).");

            foreach (var stage in stages)
            {
                foreach (string id in stage.notes)
                    if (!guaranteed.Contains(id))
                        throw new FormatException($"{stage.id}단계에서 필요한 자료가 없습니다 ({id}).");
                foreach (string id in stage.inspect)
                    if (Source(id).stage != stage.id || Source(id).kind != "inspect")
                        throw new FormatException($"{stage.id}단계의 조사 지점을 확인하세요 ({id}).");
                foreach (string id in stage.visible)
                    if (Source(id).stage != stage.id || Source(id).kind != "visible")
                        throw new FormatException($"{stage.id}단계의 관찰 대상을 확인하세요 ({id}).");
                foreach (string id in stage.saveOnExit)
                {
                    var source = Source(id);
                    if (source.stage != stage.id || (source.kind != "inspect" && source.kind != "dossier"))
                        throw new FormatException($"{stage.id}단계의 인계 자료를 확인하세요 ({id}).");
                    guaranteed.Add(id);
                }
            }
        }
    }
}
