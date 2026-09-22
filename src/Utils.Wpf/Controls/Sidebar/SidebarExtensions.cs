namespace Utils.Wpf.Controls.Sidebar;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using DynamicData;

public static class SidebarExtensions
{
    // Recursively extracts every item, no matter how deep it is nested
    public static IEnumerable<SidebarItemBase> Flatten(this IEnumerable<SidebarItemBase> items)
    {
        if (items == null) yield break;

        foreach (var item in items)
        {
            yield return item;

            if (item is SidebarGroup group)
            {
                foreach (var child in group.Items.Flatten())
                    yield return child;
            }
        }
    }

    public static SidebarItemBase? GetLandingPage(this IEnumerable<SidebarItemBase> items)
    {
        var pages = items.Flatten().OfType<SidebarPageItem>().Where( item => item.IsEnabled );
        var landingPage = pages.FirstOrDefault(item => item.IsLandingPage);

        if (landingPage is not null)
            return landingPage;

        // return any first enabled page
        return pages.FirstOrDefault();
    }

    #region SidebarItemExtensions

    /// <summary>
    /// Programmatically triggers the selection behavior for the specified sidebar item.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>If the item is a <see cref="SidebarActionItem"/>, its underlying action is invoked.</item>
    /// <item>If the item is a <see cref="SidebarPageItem"/>, its content building process is invoked.</item>
    /// <item>Otherwise (e.g., for groups), this method does nothing.</item>
    /// </list>
    /// </remarks>
    public static void Activate(this SidebarItemBase item)
    {
        if (item == null) return;

        if (item is SidebarPageItem pageItem && item.IsEnabled && !item.IsSelected)
        {
            pageItem.BuildContentCommand.Execute().Subscribe();
        }
        else if (item is SidebarActionItem actionItem && item.IsEnabled)
        {
            actionItem.ActionCommand?.Execute().Subscribe();
        }
    }
    
    #endregion

}
