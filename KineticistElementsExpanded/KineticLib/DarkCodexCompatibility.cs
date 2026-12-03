using System.Linq;

namespace KineticistElementsExpanded.KineticLib
{
    internal static class DarkCodexCompatibility
    {
        internal static void PrepareSharedTree()
        {
            PrepareSharedTree(KineticistTree.Instance);
        }

        internal static void PrepareSharedTree(KineticistTree tree)
        {
            if (!tree.EnabledElementsExpanded)
            {
                tree.EnabledElementsExpanded = true;
                tree.BaseBasic = tree.GetAll(basic: true).Select(element => element.BaseAbility).ToArray();
                tree.BaseComposite = tree.GetAll(composite: true).Select(element => element.BaseAbility).ToArray();
                tree.BaseAll = tree.GetAll(basic: true, composite: true, archetype: true)
                    .SelectMany(element => new[] { element.BaseAbility, element.Blade.Burn }).ToArray();
            }

            tree.Composite_Void.Parent1 = tree.Gravity;
            tree.Composite_Void.Parent2 = tree.Negative;
        }
    }
}
