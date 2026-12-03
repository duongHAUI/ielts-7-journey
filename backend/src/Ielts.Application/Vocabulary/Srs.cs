using Ielts.Domain.Vocabulary;

namespace Ielts.Application.Vocabulary;

public record SrsState(double Ease, int IntervalDays, int Repetitions, int Lapses);

public record SrsResult(double Ease, int IntervalDays, int Repetitions, int Lapses, DateTime DueAt, VocabStatus Status, int Quality);

/// <summary>
/// Spaced repetition scheduler (SM-2 variant with Anki-style Again/Hard/Good/Easy buttons).
/// Pure and deterministic so it can be unit-tested.
/// </summary>
public static class Srs
{
    public const double MinEase = 1.3;
    public const int MaxIntervalDays = 365;
    public const int MasteredIntervalDays = 21;

    public static SrsResult Schedule(SrsState s, VocabRating rating, DateTime nowUtc)
    {
        var ease = s.Ease <= 0 ? 2.5 : s.Ease;
        var reps = s.Repetitions;
        var lapses = s.Lapses;
        int interval;
        DateTime due;

        switch (rating)
        {
            case VocabRating.Again:
                ease = Math.Max(MinEase, ease - 0.2);
                if (reps > 0) lapses++;
                reps = 0;
                interval = 0;
                due = nowUtc.AddMinutes(10); // see it again in this session
                break;

            case VocabRating.Hard:
                ease = Math.Max(MinEase, ease - 0.15);
                if (reps == 0) { interval = 0; due = nowUtc.AddHours(12); }
                else { interval = Math.Max(s.IntervalDays + 1, (int)Math.Round(s.IntervalDays * 1.2)); due = nowUtc.AddDays(interval); }
                reps++;
                break;

            case VocabRating.Good:
                interval = reps switch
                {
                    0 => 1,
                    1 => 3,
                    _ => Math.Max(s.IntervalDays + 1, (int)Math.Round(s.IntervalDays * ease)),
                };
                due = nowUtc.AddDays(interval);
                reps++;
                break;

            default: // Easy
                interval = reps == 0 ? 4 : Math.Max(s.IntervalDays + 2, (int)Math.Round(Math.Max(1, s.IntervalDays) * ease * 1.3));
                ease += 0.15;
                due = nowUtc.AddDays(interval);
                reps++;
                break;
        }

        interval = Math.Min(interval, MaxIntervalDays);
        if (interval > 0) due = nowUtc.AddDays(interval);
        var status = interval >= MasteredIntervalDays ? VocabStatus.Mastered : reps > 0 ? VocabStatus.Reviewing : VocabStatus.Learning;
        var quality = rating switch { VocabRating.Again => 1, VocabRating.Hard => 3, VocabRating.Good => 4, _ => 5 };
        return new SrsResult(Math.Round(ease, 2), interval, reps, lapses, due, status, quality);
    }

    /// <summary>Human readable next-review hint shown on the rating buttons.</summary>
    public static string Preview(SrsState s, VocabRating r, DateTime now)
    {
        var res = Schedule(s, r, now);
        var span = res.DueAt - now;
        return span.TotalHours < 1 ? $"{Math.Max(1, (int)span.TotalMinutes)} phút"
            : span.TotalDays < 1 ? $"{(int)Math.Round(span.TotalHours)} giờ"
            : span.TotalDays < 30 ? $"{(int)Math.Round(span.TotalDays)} ngày"
            : $"{Math.Round(span.TotalDays / 30, 1)} tháng";
    }
}
