using System;

namespace PhantomThief
{
    // Reorder the four positions and independently relabel 8/4/2/1 at each one.
    // Every record, including decoys, uses the same bijection for a given position.
    // This preserves pairs, triples and distinct results for all record combinations.
    internal sealed class LockGenerator
    {
        private readonly Random random;

        internal LockGenerator(int seed) => random = new Random(seed);

        internal void Generate(Stage target, Stage template, string previous)
        {
            int letters = LetterCount(template.answer);
            int[] positions = { 0, 1, 2, 3 };
            int[] weights = { 8, 4, 2, 1 };
            var code = new char[4];
            for (int attempt = 0; attempt < 32; ++attempt)
            {
                Shuffle(positions);
                for (int digit = 0; digit < 4; ++digit)
                {
                    Shuffle(weights);
                    int result = 0;
                    for (int i = 0; i < template.cards.Length; ++i)
                    {
                        var source = template.cards[i];
                        int mask = 0;
                        for (int bit = 0; bit < 4; ++bit)
                            if (source.HasDot(positions[digit], bit))
                                mask |= weights[bit];
                        target.cards[i].marks[digit] = mask;
                        if (template.correctCards.Length == 0 || source.id == template.correctCards[i / 2])
                            result ^= mask;
                    }
                    code[digit] = HexDigit.Symbol(result);
                }
                string answer = new string(code);
                if (answer != previous && answer != template.answer && LetterCount(answer) == letters)
                {
                    target.answer = answer;
                    return;
                }
            }

            // Bounded fallback. The four distinct digits in each source lock give
            // three non-identity rotations, at most one of which was just played.
            for (int shift = 1; shift < 4; ++shift)
            {
                string answer = template.answer.Substring(shift) + template.answer.Substring(0, shift);
                if (answer == previous || answer == template.answer) continue;
                for (int i = 0; i < template.cards.Length; ++i)
                    for (int digit = 0; digit < 4; ++digit)
                        target.cards[i].marks[digit] = template.cards[i].marks[(digit + shift) % 4];
                target.answer = answer;
                return;
            }
            throw new InvalidOperationException($"Cannot vary the lock at stage {template.id}.");
        }

        private void Shuffle(int[] items)
        {
            for (int i = items.Length - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static int LetterCount(string answer)
        {
            int count = 0;
            foreach (char c in answer)
                if (c >= 'A') ++count;
            return count;
        }
    }
}
