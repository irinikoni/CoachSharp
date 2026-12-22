using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;

var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CoachSharp");
Directory.CreateDirectory(dir);
File.WriteAllText(Path.Combine(dir, "settings.json"), """{"gsi_token":"cisampletoken","win_w":1240,"win_h":820}""");

var random = new Random(7);
string[] maps = ["de_mirage", "de_inferno", "de_nuke", "de_ancient", "de_dust2", "de_anubis"];
var rows = Enumerable.Range(0, 14).Select(i =>
{
    int rounds = random.Next(18, 25), kills = random.Next(10, 27), deaths = random.Next(11, 21);
    int shots = random.Next(260, 420), hits = shots * random.Next(14, 24) / 100;
    var map = maps[i % maps.Length];
    return new PlayerMatchStats
    {
        MatchId = $"sample_{i:00}",
        SteamId64 = 76561198000000001,
        PlayerName = "Sample player",
        Map = map,
        MapDisplay = DemoAnalyzer.PrettyMapName(map),
        PlayedAtUtc = DateTimeOffset.UtcNow.AddDays(-i).ToUnixTimeSeconds(),
        RoundsPlayed = rounds,
        RoundsWon = random.Next(7, 14),
        WonMatch = i % 3 != 0,
        Kills = kills,
        Deaths = deaths,
        Assists = random.Next(2, 8),
        Headshots = kills * random.Next(30, 60) / 100,
        TotalDamage = rounds * random.Next(62, 98),
        KastRounds = rounds * random.Next(60, 80) / 100,
        OpeningWins = random.Next(1, 5),
        OpeningLosses = random.Next(1, 5),
        TradeKills = random.Next(1, 6),
        DeathsTraded = random.Next(1, 6),
        ClutchesAttempted = random.Next(1, 4),
        ClutchesWon = random.Next(0, 2),
        FlashesThrown = random.Next(4, 14),
        EnemiesFlashed = random.Next(2, 12),
        EnemyFlashS = random.Next(5, 25),
        SmokesThrown = random.Next(3, 10),
        HesThrown = random.Next(1, 7),
        MolotovsThrown = random.Next(1, 7),
        HeDamage = random.Next(20, 120),
        FireDamage = random.Next(10, 90),
        UnusedUtilOnDeath = random.Next(1, 9),
        UnusedUtilValueOnDeath = random.Next(200, 2000),
        ShotsFired = shots,
        ShotsHit = hits,
        HeadHits = hits * 2 / 10,
        ChestHits = hits * 4 / 10,
        StomachHits = hits * 2 / 10,
        LimbHits = hits * 2 / 10,
        StrafeEligibleShots = shots / 2,
        ProperStrafeShots = shots * random.Next(25, 40) / 100,
        Rating = 0.8 + random.NextDouble() * 0.6,
    };
}).ToList();

var ledger = new MatchLedgerStore(Path.Combine(dir, "matches.db"));
ledger.UpsertPlayerMatchStats(rows);
Console.WriteLine($"seeded {rows.Count} matches");
