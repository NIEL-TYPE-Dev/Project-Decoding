using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PhantomThief
{
    // Each of the four positions represents a separate 8/4/2/1 group.
    internal static class HexDigit
    {
        private const string Symbols = "0123456789ABCDEF";
        public const string Legend = "10=A   11=B   12=C   13=D   14=E   15=F";

        public static char Symbol(int value) => Symbols[value];
        public static bool IsSymbol(char key) => Symbols.IndexOf(key) >= 0;
        public static bool IsInput(char key) => IsSymbol(key) || (key >= 'a' && key <= 'f');
        public static char Normalize(char key) => char.ToUpperInvariant(key);
    }

    [Serializable]
    public sealed class RecordCardData
    {
        public string id, info;
        public int[] marks;

        // Each printed numeral has a fixed column, from 8 on the left to 1 on the right.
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
        public int requiredRecords, requiredDigits, attempts, escapeSeconds, penaltySeconds;
        public bool requiresSourceRead, onlyOnExplicitSubmit;
        public string screen;
    }

    [Serializable]
    public sealed class NotebookRules
    {
        public string[] initialEntries, eligibleKinds;
        public string addOn, deduplicateBy;
        public bool showMissing, showProgress, highlightAll;
    }

    [Serializable]
    public sealed class TravelRules
    {
        public string openLabel, returnLabel, fromScreen, returnScreen, mode, targets;
        public bool replayClear, submitWhileAway;
    }

    [Serializable]
    public sealed class ScreenFlow
    {
        public string initial, startLabel, backLabel, editRecordsIn, showMarksIn;
        public bool autoOpen, oneDigitAtATime, autoSum, perDigitFeedback;
        public bool clearMarksOnSelectionChange, keepInputOnSelectionChange;
    }

    [Serializable]
    public sealed class GuideRules
    {
        public string source;
        public int[] example;
        public int result;
        public bool blockBackground, showPersistentRule;

        public bool HasMark(int row, int column) =>
            row >= 0 && row < example.Length && column >= 0 && column < 4 &&
            (example[row] & (8 >> column)) != 0;
    }

    [Serializable]
    public sealed class ExploreObject
    {
        public string id, @object, parent;
        public int stage;
        public int[] rect, polygon;
        public bool save;

        // Coordinates belong to the current illustration, including the cart and folder close-ups.
        public bool Contains(float x, float y)
        {
            if (x < rect[0] || y < rect[1] || x >= rect[0] + rect[2] || y >= rect[1] + rect[3])
                return false;
            if (polygon == null || polygon.Length == 0) return true;

            // Odd crossings of a horizontal ray also handle the concave wax outline.
            bool inside = false;
            for (int i = 0, j = polygon.Length - 2; i < polygon.Length; j = i, i += 2)
            {
                int ax = polygon[j], ay = polygon[j + 1], bx = polygon[i], by = polygon[i + 1];
                if ((ay > y) != (by > y) && x < ax + (y - ay) * (bx - ax) / (by - ay))
                    inside = !inside;
            }
            return inside;
        }
    }

    [Serializable]
    public sealed class ExplorationRules
    {
        public string button, origin, fit;
        public int[] viewBox, availableOnRevisit;
        public ExploreObject[] objects;
    }

    [Serializable]
    public sealed class DeductionHint
    {
        public string line;
        public string[] requires;
    }

    [Serializable]
    public sealed class Stage
    {
        public int id;
        public string location, incident, line, afterUnlock, action, nextLabel, skill, mode, play, art, exploreArt;
        public DeductionHint[] hints;
        public string[] inspect, visible, references, recordLabels;
        public RecordCardData[] cards;
        public string[] correctCards;
        public string answer, solution;

        public RecordCardData Card(int row, int column) => cards[row * 2 + column];

        // The story and deduction rules are read-only. Only the lock is session-specific.
        internal Stage CopyForPlay()
        {
            var copy = (Stage)MemberwiseClone();
            copy.cards = Array.ConvertAll(cards, c => new RecordCardData
            {
                id = c.id, info = c.info, marks = (int[])c.marks.Clone()
            });
            return copy;
        }
    }

    [Serializable]
    public sealed class StageBook
    {
        public string version;
        public string[] roles, briefing;
        public int[] weights;
        public Stage[] stages;
        public Evidence[] sources;
        public SubmitRules submit;
        public NotebookRules notebook;
        public TravelRules travel;
        public ScreenFlow screenFlow;
        public GuideRules guide;
        public ExplorationRules exploration;

        internal StageBook CopyForPlay()
        {
            var copy = (StageBook)MemberwiseClone();
            copy.stages = Array.ConvertAll(stages, stage => stage.CopyForPlay());
            return copy;
        }

        public Evidence Source(string id)
        {
            foreach (var source in sources)
                if (source.id == id) return source;
            throw new FormatException($"수첩 자료를 찾을 수 없습니다 ({id}).");
        }

        public static StageBook Parse(string json)
        {
            // JsonUtility cannot read arrays of arrays. Flatten the polygons and
            // encode each example row like one digit of an ordinary record card.
            const string pair = @"\[\s*\d+\s*,\s*\d+\s*\]";
            const string pattern = @"""polygon""\s*:\s*\[\s*(" + pair + @"(?:\s*,\s*" + pair + @")*)\s*\]";
            string flat = Regex.Replace(json, pattern, m =>
                "\"polygon\":[" + m.Groups[1].Value.Replace("[", "").Replace("]", "") + "]");
            const string row = @"\[\s*[8421](?:\s*,\s*[8421])*\s*\]";
            const string sample = @"""example""\s*:\s*\[\s*" + row + @"(?:\s*,\s*" + row + @")*\s*\]";
            flat = Regex.Replace(flat, sample, m => Regex.Replace(m.Value, row, PracticeMarks));
            var book = JsonUtility.FromJson<StageBook>(flat);
            if (book == null || book.version != "0.23" || book.stages?.Length != 5 ||
                book.roles?.Length != 3 || Array.Exists(book.roles, string.IsNullOrWhiteSpace) ||
                book.weights?.Length != 4 || book.weights[0] != 8 || book.weights[1] != 4 ||
                book.weights[2] != 2 || book.weights[3] != 1 ||
                book.submit == null || book.submit.requiredDigits != 4 || book.submit.requiredRecords != 3 ||
                book.submit.attempts != 3 || book.submit.requiresSourceRead ||
                book.submit.escapeSeconds != 50 || book.submit.penaltySeconds != 10 ||
                book.submit.screen != "decode" || !book.submit.onlyOnExplicitSubmit)
                throw new FormatException("v0.23 스테이지 구성과 제출 규칙을 확인하세요.");

            for (int i = 0; i < book.stages.Length; i++)
                ValidateStage(book.stages[i], i + 1);
            book.ValidateFlow();
            book.ValidateSources();
            book.ValidateExploration();
            return book;
        }

        private static string PracticeMarks(Match row)
        {
            int mask = 0;
            foreach (char c in row.Value)
            {
                if (c < '0' || c > '9') continue;
                int weight = c - '0';
                if ((mask & weight) != 0) throw new FormatException("훈련 기록에 같은 숫자가 두 번 있습니다.");
                mask |= weight;
            }
            return mask.ToString();
        }

        private static void ValidateStage(Stage stage, int number)
        {
            bool fixedMarks = number == 5;
            int cardsPerRow = fixedMarks ? 1 : 2;
            if (stage == null || stage.id != number || string.IsNullOrWhiteSpace(stage.location) ||
                string.IsNullOrWhiteSpace(stage.incident) || string.IsNullOrWhiteSpace(stage.line) ||
                string.IsNullOrWhiteSpace(stage.afterUnlock) || string.IsNullOrWhiteSpace(stage.action) ||
                stage.hints?.Length != (fixedMarks ? 0 : 3) ||
                Array.Exists(stage.hints, hint => hint == null || string.IsNullOrWhiteSpace(hint.line) ||
                    hint.requires == null) ||
                (!fixedMarks && (stage.hints[0].requires.Length != 0 || string.IsNullOrWhiteSpace(stage.nextLabel))) ||
                stage.answer?.Length != 4 || !Array.TrueForAll(stage.answer.ToCharArray(), HexDigit.IsSymbol) ||
                stage.correctCards?.Length != (fixedMarks ? 0 : 3) || stage.cards?.Length != 3 * cardsPerRow ||
                string.IsNullOrWhiteSpace(stage.art) || stage.recordLabels?.Length != 3 ||
                Array.Exists(stage.recordLabels, string.IsNullOrWhiteSpace) ||
                stage.inspect == null || stage.visible == null || stage.references == null)
                throw new FormatException($"{number}단계 데이터를 확인하세요.");

            if (fixedMarks && (stage.inspect.Length != 0 || stage.visible.Length != 0 || stage.references.Length != 0))
                throw new FormatException("천장문은 조사 없이 세 표식을 바로 해독합니다.");

            for (int row = 0; row < 3; row++)
            {
                string rowId = ((char)('A' + row)).ToString();
                for (int column = 0; column < cardsPerRow; column++)
                {
                    var card = stage.cards[row * cardsPerRow + column];
                    string expected = fixedMarks ? rowId : $"{rowId}{column + 1}";
                    if (card == null || card.id != expected || string.IsNullOrWhiteSpace(card.info) ||
                        card.marks?.Length != 4 || Array.Exists(card.marks, value => value < 0 || value > 15))
                        throw new FormatException($"{number}단계 {expected}의 기록 또는 표식이 잘못되었습니다.");
                }
                if (!fixedMarks && stage.correctCards[row] != stage.Card(row, 0).id &&
                    stage.correctCards[row] != stage.Card(row, 1).id)
                    throw new FormatException($"{number}단계의 정답 기록을 확인하세요.");
            }
        }

        // The JSON describes a fixed ruleset. Reject files requiring unsupported interactions.
        private void ValidateFlow()
        {
            if (screenFlow == null || screenFlow.initial != "investigate" || screenFlow.autoOpen ||
                screenFlow.editRecordsIn != "investigate" || screenFlow.showMarksIn != "decode" ||
                !screenFlow.oneDigitAtATime || screenFlow.autoSum || screenFlow.perDigitFeedback ||
                !screenFlow.clearMarksOnSelectionChange || !screenFlow.keepInputOnSelectionChange ||
                string.IsNullOrWhiteSpace(screenFlow.startLabel) || string.IsNullOrWhiteSpace(screenFlow.backLabel))
                throw new FormatException("조사와 해독 화면 규칙을 확인하세요.");

            if (travel == null || travel.fromScreen != "investigate" || travel.returnScreen != "investigate" ||
                travel.mode != "inspectOnly" || travel.targets != "visitedClearedLocations" ||
                travel.replayClear || travel.submitWhileAway || string.IsNullOrWhiteSpace(travel.openLabel) ||
                string.IsNullOrWhiteSpace(travel.returnLabel))
                throw new FormatException("재방문 규칙을 확인하세요.");

            if (notebook == null || notebook.initialEntries?.Length != 0 || notebook.addOn != "openSourceDetail" ||
                notebook.eligibleKinds?.Length != 1 || notebook.eligibleKinds[0] != "inspect" ||
                notebook.deduplicateBy != "id" || notebook.showMissing || notebook.showProgress || notebook.highlightAll)
                throw new FormatException("조사 수첩 규칙을 확인하세요.");

            if (guide == null || guide.source != "manual" || guide.example?.Length != 3 ||
                guide.example[0] != (8 | 4 | 1) || guide.example[1] != (8 | 2) || guide.example[2] != (8 | 1) ||
                !guide.blockBackground || guide.showPersistentRule || guide.result != 14)
                throw new FormatException("보안 매뉴얼과 해독 훈련 기록을 확인하세요.");
        }

        private void ValidateSources()
        {
            if (sources == null || briefing == null ||
                !new HashSet<string>(briefing).SetEquals(new[] { "gateNote", guide.source, "locationRule", "caseRule", "hatchRule" }))
                throw new FormatException("수첩 자료가 누락되었습니다.");

            var ids = new HashSet<string>();
            foreach (var source in sources)
                if (source == null || string.IsNullOrWhiteSpace(source.id) || !ids.Add(source.id) ||
                    source.stage < 0 || source.stage >= stages.Length ||
                    string.IsNullOrWhiteSpace(source.label) || string.IsNullOrWhiteSpace(source.text))
                    throw new FormatException("수첩 자료의 중복, 내용, 소속 단계(잠입 전 또는 1~4단계)를 확인하세요.");

            // References name discoverable evidence, never a required inventory.
            var available = new HashSet<string>();
            foreach (string id in briefing)
                if (Source(id).kind != "brief" || Source(id).stage != 0 || !available.Add(id))
                    throw new FormatException($"잠입 전 작전 자료를 확인하세요 ({id}).");

            foreach (var stage in stages)
            {
                foreach (string id in stage.inspect)
                    if (Source(id).stage != stage.id || Source(id).kind != "inspect" || !available.Add(id))
                        throw new FormatException($"{stage.id}단계의 조사 지점을 확인하세요 ({id}).");
                foreach (string id in stage.visible)
                    if (Source(id).stage != stage.id || Source(id).kind != "visible")
                        throw new FormatException($"{stage.id}단계의 관찰 대상을 확인하세요 ({id}).");
                foreach (string id in stage.references)
                    if (!available.Contains(id))
                        throw new FormatException($"{stage.id}단계의 참고 자료를 확인하세요 ({id}).");

                foreach (var hint in stage.hints)
                foreach (string id in hint.requires)
                    if (Array.IndexOf(stage.inspect, id) < 0 && Array.IndexOf(stage.visible, id) < 0 &&
                        (Array.IndexOf(stage.references, id) < 0 || Source(id).kind != "inspect"))
                        throw new FormatException($"{stage.id}단계 힌트에 필요한 자료를 확인하세요 ({id}).");
            }
        }

        private void ValidateExploration()
        {
            if (exploration == null || string.IsNullOrWhiteSpace(exploration.button) ||
                exploration.viewBox?.Length != 2 || exploration.viewBox[0] != 416 || exploration.viewBox[1] != 294 ||
                exploration.origin != "topLeft" || exploration.fit != "contain" ||
                exploration.availableOnRevisit == null || exploration.objects == null)
                throw new FormatException("탐색 화면의 기준 좌표와 재방문 목록을 확인하세요.");

            var targets = new HashSet<string>();
            foreach (var item in exploration.objects)
            {
                if (item == null || item.stage < 1 || item.stage > stages.Length || !targets.Add(item.id))
                    throw new FormatException("중복되거나 잘못된 탐색 대상이 있습니다.");
                var stage = stages[item.stage - 1];
                if (!string.IsNullOrEmpty(item.parent) &&
                    !Array.Exists(exploration.objects, container => container != null &&
                        container.id == item.parent && container.stage == item.stage &&
                        !container.save && string.IsNullOrEmpty(container.parent)))
                    throw new FormatException($"탐색 영역의 상위 그림을 확인하세요 ({item.id}).");
                int[] r = item.rect;
                if (Array.IndexOf(item.save ? stage.inspect : stage.visible, item.id) < 0 ||
                    r?.Length != 4 || r[0] < 0 || r[1] < 0 || r[2] <= 0 || r[3] <= 0 ||
                    r[0] + r[2] > exploration.viewBox[0] || r[1] + r[3] > exploration.viewBox[1])
                    throw new FormatException($"탐색 영역과 수첩 저장 여부를 확인하세요 ({item.id}).");
                var points = item.polygon;
                if (points == null || points.Length == 0) continue;
                if (points.Length < 6 || points.Length % 2 != 0)
                    throw new FormatException($"다각형에는 꼭짓점이 세 개 이상 필요합니다 ({item.id}).");
                for (int i = 0; i < points.Length; i += 2)
                    if (points[i] < r[0] || points[i] > r[0] + r[2] ||
                        points[i + 1] < r[1] || points[i + 1] > r[1] + r[3])
                        throw new FormatException($"탐색 영역을 벗어난 꼭짓점입니다 ({item.id}).");
            }
            foreach (var stage in stages)
            {
                bool hasObjects = stage.inspect.Length + stage.visible.Length > 0;
                if (hasObjects != !string.IsNullOrWhiteSpace(stage.exploreArt) ||
                    !targets.IsSupersetOf(stage.inspect) || !targets.IsSupersetOf(stage.visible))
                    throw new FormatException($"{stage.id}단계의 탐색 그림과 물건을 확인하세요.");
            }
        }
    }
}
