using System;
using System.Collections.Generic;
using Lunhui.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Lunhui.Prototype
{
    public static class TalentInteractionChecks
    {
        public static List<string> Run(PrototypeApp app)
        {
            var checks = new List<string>();
            RunRuleChecks(checks);
            RunPageChecks(app, checks);
            return checks;
        }

        private static void RunRuleChecks(List<string> checks)
        {
            GameplayConfig.EnsureLoaded();
            var state = new PrototypeState { Version = 3, Level = 25, Career = 0, ChapterClearedMask = 0b11, Essence = 500 };
            state.Sanitize();
            Require(TalentState.Total(state) == CombatMath.TalentPointsTotal(25, 2, 0) && TalentState.Total(state) == 7,
                "Talent points follow the shared level, chapter and rebirth rule", checks);
            Require(TalentState.Remaining(state) == 7 && TalentState.Used(state) == 0, "A fresh hero owns every talent point", checks);

            Require(TalentState.Learn(state, "atk_t3", out _), "A career talent can be learned", checks);
            Require(TalentState.Learn(state, "atk_t3", out _), "The same talent can be raised again", checks);
            Require(TalentState.Learn(state, "atk_t3", out _), "A talent reaches its third rank", checks);
            Require(TalentState.RankOf(state, "atk_t3") == 3 && TalentState.Used(state) == 3 && TalentState.Remaining(state) == 4,
                "Each rank consumes exactly one talent point", checks);
            Require(!TalentState.Learn(state, "atk_t3", out string capped) && capped.Length > 0 && TalentState.RankOf(state, "atk_t3") == 3,
                "A maxed talent refuses further points", checks);
            Require(!TalentState.Learn(state, "def_t1", out _), "Another career's talent cannot be learned", checks);
            Require(Math.Abs(TalentState.AttackPercent(state) - CombatMath.TalentValue(0, "atk_t3", 3)) < 1e-9,
                "Talent bonuses come from the shared rule table", checks);

            Require(TalentState.Learn(state, "atk_t1", out _), "A second talent of the same career can be learned", checks);
            Require(Math.Abs(TalentState.SkillBonus(state) - 0.15) < 1e-9 && TalentState.UltimateBonus(state) == 0,
                "Skill and ultimate bonuses stay on their own talents", checks);
            Require(CombatMath.SkillMultiplier(0, "skill", TalentState.SkillBonus(state), TalentState.UltimateBonus(state))
                > CombatMath.SkillMultiplier(0, "skill", 0, 0), "A skill talent raises the shared skill multiplier", checks);

            var poor = new PrototypeState { Version = 3, Level = 1, Career = 0, Essence = 500 };
            poor.Sanitize();
            Require(!TalentState.Learn(poor, "atk_t1", out string broke) && broke.Length > 0 && TalentState.Used(poor) == 0,
                "A level one hero has no talent points to spend", checks);

            int essence = state.Essence;
            Require(TalentState.Reset(state, out _), "Resetting returns every invested point", checks);
            Require(state.Essence == essence - GameplayConfig.level.talentResetEssenceCost && TalentState.Used(state) == 0
                && TalentState.Remaining(state) == TalentState.Total(state),
                "A reset charges the shared essence cost and clears ranks", checks);

            Require(TalentState.Learn(state, "atk_t2", out _), "Points can be reinvested after a reset", checks);
            state.Essence = 0;
            Require(!TalentState.Reset(state, out string short0) && short0.Length > 0 && TalentState.RankOf(state, "atk_t2") == 1,
                "A reset without essence keeps the current talents", checks);

            var agi = new PrototypeState { Version = 3, Level = 30, Career = 2, Essence = 100 };
            agi.Sanitize();
            TalentState.Learn(agi, "agi_t1", out _);
            TalentState.Learn(agi, "agi_t3", out _);
            Require(CombatMath.SkillCooldown(2, "skill", TalentState.CooldownReduction(agi)) < CombatMath.SkillCooldown(2, "skill", 0),
                "A cooldown talent shortens the shared skill cooldown", checks);
            Require(CombatMath.CritChance(2, TalentState.CritBonus(agi)) > CombatMath.CritChance(2, 0),
                "A crit talent raises the shared crit chance", checks);

            var guard = new PrototypeState { Version = 3, Level = 30, Career = 1, Essence = 100 };
            guard.Sanitize();
            TalentState.Learn(guard, "def_t1", out _);
            double scale = GameplayConfig.combat.guardDamageScale * (1 - TalentState.GuardReduction(guard));
            Require(CombatMath.EnemyHitDamage(100, 0, scale, false) < CombatMath.EnemyHitDamage(100, 0, GameplayConfig.combat.guardDamageScale, false),
                "A guard talent deepens the shared guard reduction", checks);

            int attackBefore = AdventureCombat.BaseAttack(state);
            TalentState.Learn(state, "atk_t3", out _);
            Require(AdventureCombat.BaseAttack(state) > attackBefore, "An attack talent raises the hero attack used in combat", checks);

            var dirty = new PrototypeState { Version = 3, Level = 1, Career = 0, Essence = 0 };
            dirty.Talents = new List<TalentRankEntry>
            {
                new TalentRankEntry { Id = "atk_t3", Rank = 9 },
                new TalentRankEntry { Id = "atk_t3", Rank = 2 },
                new TalentRankEntry { Id = "no_such_talent", Rank = 3 },
                new TalentRankEntry { Id = "atk_t1", Rank = 2 }
            };
            dirty.Sanitize();
            Require(dirty.Talents.Count == 0 && TalentState.Used(dirty) == 0,
                "Sanitizing drops unknown, duplicate and over-budget talents", checks);
        }

        private static void RunPageChecks(PrototypeApp app, List<string> checks)
        {
            PrototypeState state = app.State;
            state.Career = 0;
            state.Level = 30;
            state.ChapterClearedMask = 0;
            state.NgLevel = 0;
            state.Talents = new List<TalentRankEntry>();
            state.Essence = 100;
            state.Sanitize();
            app.ShowPage("talent");

            TalentDef[] talents = TalentState.Talents(state.Career);
            int total = TalentState.Total(state);
            Require(total >= 3 && Find("TalentLearn0") != null && Find("TalentLearn1") != null && Find("TalentLearn2") != null,
                "The talent page lists every talent of the current career", checks);

            Click("TalentLearn0");
            Require(TalentState.RankOf(state, talents[0].id) == 1 && TalentState.Used(state) == 1,
                "Clicking a talent button invests one point", checks);
            Click("TalentLearn0");
            Click("TalentLearn0");
            Require(TalentState.RankOf(state, talents[0].id) == talents[0].maxRank && !Find("TalentLearn0").interactable,
                "A maxed talent button is disabled", checks);

            int essence = state.Essence;
            Click("TalentReset");
            Click("CancelDialog");
            Require(state.Essence == essence && TalentState.Used(state) == talents[0].maxRank,
                "Cancelling a reset keeps points and essence", checks);
            Click("TalentReset");
            Click("ConfirmDialog");
            Require(state.Essence == essence - GameplayConfig.level.talentResetEssenceCost && TalentState.Used(state) == 0,
                "A confirmed reset charges essence and clears ranks", checks);

            Click("TalentLearn1");
            state.Essence = 0;
            app.ShowPage("talent");
            Require(!Find("TalentReset").interactable, "A reset without essence is disabled", checks);
            state.Essence = 100;

            Click("BackToEquipment");
            Require(app.CurrentPage == "equipment", "The talent page returns to the equipment page", checks);
            Click("OpenTalent");
            Require(app.CurrentPage == "talent", "The equipment page opens the talent page", checks);

            app.ShowPage("home");
        }

        private static Button Find(string name)
        {
            foreach (Button candidate in UnityEngine.Object.FindObjectsOfType<Button>())
                if (candidate.name == name) return candidate;
            return null;
        }

        private static void Click(string name)
        {
            Button button = Find(name);
            if (button == null) throw new InvalidOperationException("Button missing: " + name);
            if (!button.interactable) throw new InvalidOperationException("Button disabled: " + name);
            button.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
        }

        private static void Require(bool condition, string message, List<string> checks)
        {
            if (!condition) throw new InvalidOperationException("Talent check failed: " + message);
            checks.Add(message);
        }
    }
}
