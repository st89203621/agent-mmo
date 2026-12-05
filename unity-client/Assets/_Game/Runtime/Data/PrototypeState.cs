using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lunhui
{
    [Serializable]
    public sealed class PrototypeState
    {
        /// <summary>旧存档没有该字段时保持 1，Sanitize 里的 Migrate 才会回填章节与旧装备。</summary>
        public int Version = 1;
        public int ChapterClearedMask;
        public int NgLevel;
        public int ChapterBadges;
        public string Nickname = "";
        public int Career;
        public int Server;
        public int Level = 1;
        public int Coins = 12000;
        public int Ore = 80;
        public int Essence = 30;
        public int EquipmentQuality = 1;
        public int EnchantLevel;
        public int ActivePet;
        public int PetLevel = 1;
        public bool IntroComplete;
        public bool GuildJoined;
        public int Contribution;
        public bool UseMaleModel;
        public int Experience;
        public int[] RealmKills = new int[7];
        public int MemoryMask;
        public int BossMask;
        public int TreasureMask;
        public int[] SubmapKills = new int[21];
        public int[] SubmapMemories = new int[21];
        public int SubmapBossMask;
        public int SubmapTreasureMask;
        public int[] ChestDailyDay = new int[21];
        public int FishStock;
        public int[] FishStockByRarity = new int[3];
        public int Herbs;
        public int CookCount;
        public List<string> FishSpecies = new List<string>();
        public int FoodBuff;
        public float FoodBuffRemaining;
        public int FishTotal;
        public int HerbTotal;
        public int AchievementClaimed;
        public int DailyDay;
        public bool DailyAccepted;
        public int[] DailyBase = new int[3];
        public int DailyClaimedMask;
        public int DailyNormalKills;
        public int DailyEliteKills;
        public int GuideStep;
        public List<EquipItem> Inventory = new List<EquipItem>();
        public List<TalentRankEntry> Talents = new List<TalentRankEntry>();
        public CharacterAppearance Appearance = new CharacterAppearance();

        public static PrototypeState Create(bool demo)
        {
            if (!demo)
            {
                Rules.GameplayConfig.EnsureLoaded();
                return new PrototypeState
                {
                    Coins = Rules.GameplayConfig.level.startingCoins,
                    Ore = Rules.GameplayConfig.level.startingOre,
                    Essence = Rules.GameplayConfig.level.startingEssence
                };
            }
            var state = new PrototypeState { Nickname = "旅人", Level = 65, Coins = 286000, Ore = 480, Essence = 160, EquipmentQuality = 4, EnchantLevel = 2, PetLevel = 8, IntroComplete = true, ChapterClearedMask = 0x7f };
            state.SeedDemoInventory();
            return state;
        }

        private void SeedDemoInventory()
        {
            Inventory = new List<EquipItem>();
            for (int slot = 0; slot < InventoryState.SlotCount; slot++)
            {
                EquipItem item = InventoryState.Create(slot, 4);
                item.Enhance = 3;
                item.Equipped = true;
                Inventory.Add(item);
            }
            Inventory.Add(InventoryState.Create(0, 3));
            Inventory.Add(InventoryState.Create(2, 5));
            Inventory.Add(InventoryState.Create(1, 2));
        }

        /// <summary>旧存档没有章节记录：按各章最后一张图的宝箱反推首通；旧加品/附魔折算成一把主武器。</summary>
        public void Migrate()
        {
            if (Version < 2)
            {
                for (int chapter = 1; chapter <= ChapterCatalog.Count; chapter++)
                {
                    int realm = ChapterCatalog.RealmOfChapter(chapter);
                    int last = ChapterCatalog.LastSubmap(chapter);
                    bool opened = last == 0
                        ? (TreasureMask & (1 << realm)) != 0
                        : (SubmapTreasureMask & (1 << (realm * 3 + last))) != 0;
                    if (opened) ChapterClearedMask |= 1 << (chapter - 1);
                }
                Version = 2;
            }
            if (Version < 3)
            {
                if (Inventory == null) Inventory = new List<EquipItem>();
                if (Inventory.Count == 0 && (EquipmentQuality > 1 || EnchantLevel > 0))
                {
                    EquipItem weapon = InventoryState.Create(0, Mathf.Clamp(EquipmentQuality, 1, 6));
                    weapon.Enhance = Mathf.Clamp(EnchantLevel, 0, InventoryState.EnhanceMax);
                    weapon.Equipped = true;
                    Inventory.Add(weapon);
                }
                if (FishStockByRarity == null || FishStockByRarity.Length != 3) FishStockByRarity = new int[3];
                if (FishStockByRarity[0] + FishStockByRarity[1] + FishStockByRarity[2] == 0 && FishStock > 0)
                    FishStockByRarity[0] = Mathf.Clamp(FishStock, 0, 99);
                Version = 3;
            }
        }

        public void ResetForRebirth()
        {
            NgLevel = Mathf.Clamp(NgLevel + 1, 0, 20);
            Level = 1;
            Experience = 0;
            ChapterClearedMask = 0;
            MemoryMask = 0;
            BossMask = 0;
            TreasureMask = 0;
            SubmapBossMask = 0;
            SubmapTreasureMask = 0;
            RealmKills = new int[7];
            SubmapKills = new int[21];
            SubmapMemories = new int[21];
            ChestDailyDay = new int[21];
            Inventory = new List<EquipItem>();
        }

        public void Sanitize()
        {
            Migrate();
            ChapterClearedMask &= 0x7f;
            NgLevel = Mathf.Clamp(NgLevel, 0, 20);
            ChapterBadges = Mathf.Clamp(ChapterBadges, 0, 999);
            InventoryState.Sanitize(this);
            TalentState.Sanitize(this);
            if (ChestDailyDay == null || ChestDailyDay.Length != 21) ChestDailyDay = new int[21];
            for (int i = 0; i < 21; i++) ChestDailyDay[i] = Mathf.Max(0, ChestDailyDay[i]);
            if (FishStockByRarity == null || FishStockByRarity.Length != 3) FishStockByRarity = new int[3];
            for (int i = 0; i < 3; i++) FishStockByRarity[i] = Mathf.Clamp(FishStockByRarity[i], 0, 99);
            FishStock = Mathf.Clamp(FishStockByRarity[0] + FishStockByRarity[1] + FishStockByRarity[2], 0, 99);
            Career = Mathf.Clamp(Career, 0, 2);
            Server = Mathf.Clamp(Server, 0, 1);
            Level = Mathf.Clamp(Level, 1, 120);
            Coins = Mathf.Clamp(Coins, 0, 100000000);
            Ore = Mathf.Clamp(Ore, 0, 1000000);
            Essence = Mathf.Clamp(Essence, 0, 1000000);
            EquipmentQuality = Mathf.Clamp(EquipmentQuality, 1, 30);
            EnchantLevel = Mathf.Clamp(EnchantLevel, 0, 10);
            ActivePet = Mathf.Clamp(ActivePet, 0, 1);
            PetLevel = Mathf.Clamp(PetLevel, 1, 30);
            Contribution = Mathf.Clamp(Contribution, 0, 1000000);
            Experience = Mathf.Clamp(Experience, 0, 10000000);
            if (RealmKills == null || RealmKills.Length != 7) RealmKills = new int[7];
            for (int i = 0; i < RealmKills.Length; i++) RealmKills[i] = Mathf.Clamp(RealmKills[i], 0, 1000000);
            MemoryMask &= 0x1fffff;
            BossMask &= 127;
            TreasureMask &= 127;
            if (SubmapKills == null || SubmapKills.Length != 21) SubmapKills = new int[21];
            if (SubmapMemories == null || SubmapMemories.Length != 21) SubmapMemories = new int[21];
            for (int i = 0; i < 21; i++) { SubmapKills[i] = Mathf.Clamp(SubmapKills[i], 0, 1000000); SubmapMemories[i] &= 7; }
            if(Appearance==null)Appearance=new CharacterAppearance();
            Appearance.Sanitize();
            Nickname = Nickname ?? "";
            FishStock = Mathf.Clamp(FishStock, 0, 99);
            Herbs = Mathf.Max(0, Herbs);
            CookCount = Mathf.Max(0, CookCount);
            if (FishSpecies == null) FishSpecies = new List<string>();
            for (int i = FishSpecies.Count - 1; i >= 0; i--)
            {
                string entry = FishSpecies[i];
                if (string.IsNullOrEmpty(entry) || FishSpecies.IndexOf(entry) < i) FishSpecies.RemoveAt(i);
            }
            FoodBuff = FoodBuff >= 1 && FoodBuff <= 3 ? FoodBuff : 0;
            FoodBuffRemaining = float.IsNaN(FoodBuffRemaining) ? 0f : Mathf.Clamp(FoodBuffRemaining, 0f, 600f);
            if (FoodBuff == 0 || FoodBuffRemaining <= 0f)
            {
                FoodBuff = 0;
                FoodBuffRemaining = 0f;
            }
            AchievementClaimed &= 0xff;
            FishTotal = Mathf.Max(0, FishTotal);
            HerbTotal = Mathf.Max(0, HerbTotal);
            DailyDay = Mathf.Max(0, DailyDay);
            if (DailyBase == null || DailyBase.Length != 3) DailyBase = new int[3];
            for (int i = 0; i < 3; i++) DailyBase[i] = Mathf.Max(0, DailyBase[i]);
            DailyClaimedMask &= 0x7;
            DailyNormalKills = Mathf.Clamp(DailyNormalKills, 0, 1000000);
            DailyEliteKills = Mathf.Clamp(DailyEliteKills, 0, 1000000);
            GuideStep = Mathf.Clamp(GuideStep, 0, GuideDirector.StepCount);
        }
    }
}


