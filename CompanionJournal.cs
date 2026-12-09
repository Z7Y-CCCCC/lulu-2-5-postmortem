namespace LuluPet;

internal enum CompanionEvent { Pet, Treat, Play, Dance, Wave, Rest, Focus }
internal readonly record struct CompanionView(string Mood, string Today, string Lifetime, string Milestone);

internal readonly record struct InteractionCounts(int Pets, int Treats, int Plays, int Dances, int Waves, int Rests, int FocusSessions)
{
    public long Interactions => (long)Pets + Treats + Plays + Dances + Waves + Rests;
    public int Tried => (Pets > 0 ? 1 : 0) + (Treats > 0 ? 1 : 0) + (Plays > 0 ? 1 : 0)
        + (Dances > 0 ? 1 : 0) + (Waves > 0 ? 1 : 0) + (Rests > 0 ? 1 : 0);

    public InteractionCounts Add(CompanionEvent activity) => activity switch
    {
        CompanionEvent.Pet => this with { Pets = Increment(Pets) },
        CompanionEvent.Treat => this with { Treats = Increment(Treats) },
        CompanionEvent.Play => this with { Plays = Increment(Plays) },
        CompanionEvent.Dance => this with { Dances = Increment(Dances) },
        CompanionEvent.Wave => this with { Waves = Increment(Waves) },
        CompanionEvent.Rest => this with { Rests = Increment(Rests) },
        CompanionEvent.Focus => this with { FocusSessions = Increment(FocusSessions) },
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };

    public InteractionCounts Normalize() => new(Math.Max(0, Pets), Math.Max(0, Treats), Math.Max(0, Plays),
        Math.Max(0, Dances), Math.Max(0, Waves), Math.Max(0, Rests), Math.Max(0, FocusSessions));

    private static int Increment(int n) => n == int.MaxValue ? n : Math.Max(0, n) + 1;
}

internal sealed record JournalDay(DateOnly Date, InteractionCounts Counts);

internal sealed class CompanionJournal
{
    // Lifetime totals are independent of the rolling calendar buckets.
    public InteractionCounts Lifetime { get; set; }
    public JournalDay?[] Days { get; set; } = [];

    public InteractionCounts On(DateOnly date) =>
        Days.FirstOrDefault(entry => entry?.Date == date)?.Counts ?? default;

    public void Record(CompanionEvent activity, DateOnly date)
    {
        Lifetime = Lifetime.Add(activity);
        var updatedDay = new JournalDay(date, On(date).Add(activity));
        Days = [updatedDay, .. Days.Where(entry => entry is not null && entry.Date != date).Take(13)];
    }

    public void Normalize(int oldPats, int oldTreats, int oldPlays)
    {
        Lifetime = Lifetime.Normalize() with
        {
            Pets = Math.Max(Math.Max(0, Lifetime.Pets), oldPats),
            Treats = Math.Max(Math.Max(0, Lifetime.Treats), oldTreats),
            Plays = Math.Max(Math.Max(0, Lifetime.Plays), oldPlays)
        };
        Days = (Days ?? []).OfType<JournalDay>().Where(entry => entry.Date != default)
            .DistinctBy(entry => entry.Date).Take(14)
            .Select(entry => entry with { Counts = entry.Counts.Normalize() }).ToArray();
    }
}
