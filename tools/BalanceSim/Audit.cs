using System.Buffers.Binary;
using System.Text;
using ChaosSurvivors;

internal static class Audit
{
    public static object Build(string root, StringBuilder md)
    {
        string[] files =
        [
            "../_native_research/extract/system/table/chara_status.tbl",
            "../_native_research/extract/system/table/chara_damage_limit.tbl",
            "../_native_research/extract/system/table/quest_player_param.tbl",
            "../_native_research/extract/system/table/skill_status.tbl",
            "../gbfr.chaos.arena/.cache/tbl_enemy/enemy.tbl"
        ];
        var tables = files.Select(relative =>
        {
            var path = Path.GetFullPath(Path.Combine(root, relative));
            var data = File.ReadAllBytes(path);
            int rows = BinaryPrimitives.ReadInt32LittleEndian(data);
            int stride = (data.Length - 8) / Math.Max(1, rows);
            return new
            {
                Name = Path.GetFileName(path), Bytes = data.Length, Rows = rows, GuessedStride = stride,
                Remainder = (data.Length - 8) % Math.Max(1, rows),
                FirstRowHex = Convert.ToHexString(data.AsSpan(8, Math.Min(stride, 64)))
            };
        }).ToArray();
        md.AppendLine("## Native evidence and assumptions");
        md.AppendLine();
        md.AppendLine("The installed Survivors log reports native 2.1.1 bindings for 40a332/p701 with uncap, crit overflow, crit damage, skill CDR, SBA gain and Rune hooks active. Its only recorded combat is a training session. The profile records 29 banked Gold and six completed run IDs. Neither file supplies build snapshots or enemy stat calibration.");
        md.AppendLine();
        foreach (var t in tables) md.AppendLine($"- {t.Name}, {t.Bytes:N0} bytes, header count {t.Rows}, inferred stride {t.GuessedStride}, remainder {t.Remainder}, first row prefix `{t.FirstRowHex}`.");
        md.AppendLine();
        md.AppendLine("Table headers and raw bytes were readable. Row schemas and equipped build values were unverified. Simulated player ATK samples 14,760–26,240, HP 47,880–78,120, crit rate 66–100%, crit-damage bonus 45–90%, baseline DEF 23%, and per-category caps 85k–2M. Skill damage/cap and normal cap inputs are 25%/25%/35%. Enemy Lv.200 setup assumptions are 450k–750k mob HP, 15.75M–26.25M boss HP and 1,312.5–2,187.5 ATK. All are explicit inputs in Simulation.cs. Actual damage motion values, attack cadence, encounter positioning, boss profiles and dodge rates need calibration. Hero kits use real mastery rules with synthetic events, stationary proxy targets, no native cooldown motion and no KO-event stream.");
        md.AppendLine();
        md.AppendLine("## B. Damage buckets and dead stats");
        md.AppendLine();
        md.AppendLine("- Native setup runs at Lv.200 for these enemies. Custom HP is clamp(base × party × custom, 0.1, 750) × (1 + 0.015 × (Lv−200)), then HP clamps to int.MaxValue. Max solo/4p authored scales are 144/286.56 for mobs, 270/537.3 for bosses, 167.4/333.126 per duo member. None reaches 750. At 4p the solo-boss authored base first reaches that clamp at custom HP 27.92×. The final integer HP clamp can bind earlier.");
        md.AppendLine("- Native enemy ATK is 1.75 × (1.35 + 0.015x + 0.00045x² + 0.0000065x³), x = max(0, Lv−200), with a 40M ATK ceiling. Production HP custom scale is 1 + 19t^1.65, t clamped at 29 minutes. Party HP is +0.33 per extra member.");
        md.AppendLine("- Might cap is 1 + 1.2 × in-run rank + 3 × Legacy rank. At equal in-run Might rank the Fresh-to-Max cap spread is 31× at rank 0 and 37/7 = 5.286× at rank 5. Candidate Legacy-only ceilings are A 6×, B 6.692×, C 5.5×. ATK-bound hits can see much less benefit. Cap-bound percentages for native and spell hits appear in each table.");
        md.AppendLine("- Skill and SBA have separate cap additions. Skybound adds up to 1,050 points to SBA cap and also supplies its post-cap type bonus. Crit damage is written without a stat clamp, but the native multiplier helper caps the added crit-damage fraction at 100. Crit rate clamps at 1,000%, yielding up to 10× excess-crit factor. Crit damage × excess crit × exclusive attack type can reach 101 × 10 × 21 = 21,210× at the helper limits, or 13,130× with a subtype bucket. These are code ceilings, subject to the final MaxSafeNativeDamage float-safe output guard. Normal, skill and SBA buckets are mutually exclusive, with charged, finisher, ranged and link additions inside the type bucket. Summon uses its own multiplier path.");
        md.AppendLine("- Spell damage uses the lesser of ATK and cap, then applies crit, excess crit and supplementary damage. Might, rank, evolution and skill/summon/SBA/Echo synergy operate before the cap. Each production spell's per-rank metrics are in C.");
        md.AppendLine("- Spell CDR floor 0.40 means 60% maximum reduction. Unbuffed catalog sources give 25 points from Arcane Haste and 20 from Legacy Haste, so 15 points of headroom remain at max rank. Native skill CDR caps at 85% and SBA gain at 450%; spell CDR contributes 1:1 and 3:1 respectively.");
        md.AppendLine();
        md.AppendLine("At max ranks, Aegis + Legacy Armor contributes 40 DEF, a five-star Bulwark contributes 18 base + 35 stacked DEF, and a representative active mastery adds 15. With the modeled 23 base DEF the combined raw value is 131.");
        var defense = new[] { 65, 80, 85 }.Select(ceiling => new
        {
            Ceiling = ceiling, AegisOnlyOverflow = Math.Max(0, 63 - ceiling),
            UnstackedOverflow = Math.Max(0, 81 - ceiling), StackedOverflow = 116 - ceiling,
            WithMasteryOverflow = 131 - ceiling
        }).ToArray();
        md.AppendLine();
        md.AppendLine("| Ceiling | Aegis + Legacy | + unstacked Bulwark | + full stacks | + illustrative mastery |");
        md.AppendLine("|---:|---:|---:|---:|---:|");
        foreach (var d in defense) md.AppendLine($"| {d.Ceiling} | {d.AegisOnlyOverflow} | {d.UnstackedOverflow} | {d.StackedOverflow} | {d.WithMasteryOverflow} |");
        md.AppendLine("The columns show overflow in points. 65% is the counterfactual baseline ceiling for the Bulwark columns; Bulwark itself raises it to 80%. Mastery can raise the ceiling to 85%.");
        md.AppendLine();
        var amount = (from index in Enumerable.Range(0, Progression.SpellCount)
                      from evolved in new[] { false, true }
                      from rank in Enumerable.Range(1, 5)
                      from bonus in Enumerable.Range(0, 6)
                      let id = (UpgradeId)index
                      let raw = SpellMath.RawCenters(id, rank, bonus, evolved)
                      select new
                      {
                          Spell = id.ToString(), Rank = rank, Evolved = evolved, Amount = bonus, RawCenters = raw,
                          Kept = Math.Min(raw, 4), Lost = Math.Max(0, raw - 4),
                          Special = id switch
                          {
                              UpgradeId.Whirlwind or UpgradeId.EarthShatter => 1 + .10 * bonus,
                              UpgradeId.AbyssalChain => SpellScheduler.ChainHopChance(evolved, rank, bonus, 1),
                              UpgradeId.GatekeeperSpin => 1 + rank + bonus + (evolved ? 3 : 0),
                              _ => 0
                          }
                      }).ToArray();
        md.AppendLine("| Spell | Rank 5, Amount 5 base retained/raw | Evolved retained/raw | Special amount value base/evolved |");
        md.AppendLine("|---|---:|---:|---:|");
        foreach (var data in amount.Where(x => x.Rank == 5 && x.Amount == 5).Chunk(2))
            md.AppendLine($"| {data[0].Spell} | {data[0].Kept}/{data[0].RawCenters} | {data[1].Kept}/{data[1].RawCenters} | {data[0].Special:F2}/{data[1].Special:F2} |");
        md.AppendLine();
        md.AppendLine("Four non-center spells have 0/0 above. Whirlwind and Earth Shatter gain +10% raw ATK per amount. Chain first hop starts at 28% + 4 points per rank above 1 + 6 per amount, capped at 58%. Evolution starts at 45% + 5 points per amount, capped at 60%. Later hop probabilities decay by 0.50/0.55, with zero chance at hop index 5/6 respectively. Gatekeeper adds uncapped slash count and refreshes exposure.");
        md.AppendLine();
        return new { tables, defense, amount, NativeInputs = new { HeroAtk = new[] { 14760, 26240 }, HeroHp = new[] { 47880, 78120 }, CritRate = new[] { 66, 100 }, CritDamage = new[] { 45, 90 }, HitCap = new[] { 85000, 2000000 }, EnemyMobHp = new[] { 450000, 750000 }, EnemyBossHp = new[] { 15750000, 26250000 }, EnemyAtk = new[] { 1312.5, 2187.5 } } };
    }
}


