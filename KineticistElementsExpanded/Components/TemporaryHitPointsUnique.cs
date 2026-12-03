using Kingmaker.Designers.Mechanics.Buffs;
using Kingmaker.Enums;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.Mechanics;

namespace KineticistElementsExpanded.Components
{
    class TemporaryHitPointsUnique : UnitBuffComponentDelegate<TemporaryHitPointsFromAbilityValueData>
    {
        public override void OnActivate()
        {
            if (IsReapplying)
                return;

            int value = Value.Calculate(base.Context);
            base.Data.Modifier = base.Owner.Stats.TemporaryHitPoints.AddModifier(value, base.Runtime, Descriptor);
        }

        public override void OnDeactivate()
        {
            if (IsReapplying)
                return;

            base.Data.Modifier?.Remove();
            base.Data.Modifier = null;
        }

        public ModifierDescriptor Descriptor;
        public ContextValue Value;
        public bool RemoveWhenHitPointsEnd;
    }
}
