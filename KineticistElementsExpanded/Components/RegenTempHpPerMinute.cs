using System;
using System.Linq;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Controllers.Units;
using Kingmaker.Designers.Mechanics.Buffs;
using Kingmaker.PubSubSystem;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs.Components;
using KineticistElementsExpanded.Components.Properties;
using Newtonsoft.Json;

namespace KineticistElementsExpanded.Components
{
    class RegenTempHpPerMinuteData
    {
        // Game time up to which regeneration has been applied. Zero means not yet initialized
        // (new ward, or a save from a version that counted rounds instead).
        [JsonProperty]
        public TimeSpan LastRegenTime;
    }

    class ForceWardRegenClock : UnitBuffComponentDelegate<RegenTempHpPerMinuteData>
    {
    }

    class RegenTempHpPerMinute : UnitBuffComponentDelegate,
        ITickEachRound, IFeatureRankHandler, IOwnerGainLevelHandler
    {
        private readonly BlueprintFeature m_Feature;
        private readonly ForceWardMaxHpGetter m_MaxHpGetter;

        public RegenTempHpPerMinute(BlueprintFeature feature, ForceWardMaxHpGetter maxHpGetter)
        {
            m_Feature = feature;
            m_MaxHpGetter = maxHpGetter;
        }

        public override void OnDeactivate()
        {
            if (!IsReapplying)
                Owner.Stats.TemporaryHitPoints.RemoveModifiersFrom(Runtime);
        }

        // The ward refills completely every round. The game does not tick rounds on the global map,
        // while resting, or when time is skipped, but the first tick back in an area refills it anyway.
        // ForceWardRegenClock and its data are unused here but kept on the blueprint for save compatibility.
        public void OnNewRound()
        {
            UpdateWard(m_MaxHpGetter.GetValue(Owner) / 2);
        }

        public void HandleUnitGainLevel()
        {
            UpdateWard(0);
        }

        public void HandleUnitGainFeatureRank(Feature feature)
        {
            if (feature.Blueprint == m_Feature)
                UpdateWard(0);
        }

        public void HandleUnitLostFeatureRank(Feature feature)
        {
            if (feature.Blueprint == m_Feature)
                UpdateWard(0);
        }

        private void UpdateWard(int regeneration)
        {
            var ward = Fact.GetComponentWithRuntime<TemporaryHitPointsUnique>();
            var wardData = ward.GetData<TemporaryHitPointsFromAbilityValueData>();
            var modifier = wardData.Modifier;
            int current = modifier != null && modifier.AppliedTo != null ? modifier.ModValue : 0;
            var tempHp = Owner.Stats.TemporaryHitPoints;

            // Older versions stored regenerated ward HP under this component instead.
            var legacy = tempHp.Modifiers.Where(m => m.Source == Fact &&
                m.SourceComponent == Runtime.SourceBlueprintComponentName).ToArray();
            current += legacy.Sum(m => Math.Max(0, m.ModValue));
            foreach (var oldModifier in legacy)
                oldModifier.Remove();

            int value = Math.Min(m_MaxHpGetter.GetValue(Owner), current + regeneration);
            if (modifier != null && modifier.AppliedTo != null && value == modifier.ModValue)
                return;

            modifier?.Remove();
            wardData.Modifier = value > 0
                ? tempHp.AddModifier(value, ward.Runtime, ward.Component.Descriptor)
                : null;
        }
    }
}
