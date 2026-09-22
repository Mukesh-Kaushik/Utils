namespace Utils.Wpf.Controls.Sidebar;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Windows;
using DynamicData;
using DynamicData.Binding;
using ReactiveUI;
using Splat;


public partial class SidebarControlView : ReactiveUserControl<SidebarControlViewModel>
{   
    public SidebarControlView()
    {
        InitializeComponent();

        
        this.WhenActivated( disposables =>
        {
             
            this
                .WhenAnyValue( v => v.ViewModel )
                .BindTo( this, v => v.DataContext )
                .DisposeWith( disposables );

            

            this.WhenAnyValue( v => v.ViewModel.ItemsSource )
                .Subscribe( src => _itemsControl.ItemsSource = src )
                .DisposeWith( disposables );


        } );
    }

    


    
}

public class SidebarControlViewModel: ReactiveObject, IActivatableViewModel
{


    #region props

    private ObservableCollectionExtended<SidebarItemBase> _itemsSource = [];
    public ObservableCollectionExtended<SidebarItemBase> ItemsSource
    {
        get => _itemsSource;
        set => this.RaiseAndSetIfChanged( ref _itemsSource, value );
    }

    private SidebarItemBase _selectedItem;
    public SidebarItemBase SelectedItem
    {
        get => _selectedItem;
        private set => this.RaiseAndSetIfChanged( ref _selectedItem, value );
    }

    private object _activeContent;
    public object ActiveContent
    {
        get => _activeContent;
        // Kept private set to match your DependencyProperty configuration
        private set => this.RaiseAndSetIfChanged( ref _activeContent, value );
    }

    private IObservable<Unit> _refreshSignal;
    public IObservable<Unit> RefreshSignal
    {
        get => _refreshSignal;
        set => this.RaiseAndSetIfChanged( ref _refreshSignal, value );
    }

    private IObservable<bool> _contextActiveSignal;
    public IObservable<bool> ContextActiveSignal
    {
        get => _contextActiveSignal;
        set => this.RaiseAndSetIfChanged( ref _contextActiveSignal, value );
    }    

    private bool _rememberLastSelection;
    public bool RememberLastSelection
    {
        get => _rememberLastSelection;
        set => this.RaiseAndSetIfChanged( ref _rememberLastSelection, value );
    }

    private Visibility _visibility;
    public Visibility Visibility
    {
        get => _visibility;
        set => this.RaiseAndSetIfChanged( ref _visibility, value );
    }
    #endregion

    public ViewModelActivator Activator { get; }
    private SidebarPageItem? _lastSelectedItem;
    private SkeletonViewModel? _skeletonViewModel;

    public SidebarControlViewModel(SkeletonViewModel? skeleton = null)
    {
        Activator = new();
        _skeletonViewModel = skeleton ?? Locator.Current.GetService<SkeletonViewModel>();

        this.WhenActivated( disposables =>
        {

            var contextStateStream = this.WhenAnyObservable( x => x.ContextActiveSignal )
                                         .StartWith( false )
                                         .Replay( 1 )
                                         .RefCount();

            var sidebarItems = this.WhenAnyValue( x => x.ItemsSource )
                                   .Where( items => items != null && items.Count > 0 );
            //1.
            this.WhenAnyObservable( x => x.ContextActiveSignal )
              .ObserveOn( RxApp.MainThreadScheduler )
              .Subscribe( isContextActive =>
              {
                  if (isContextActive)
                  {
                      // 1. CONTEXT ACTIVE: Show the sidebar
                      this.Visibility = Visibility.Visible;

                      if (ItemsSource != null)
                      {
                          var landingPage = ItemsSource.GetLandingPage() as SidebarPageItem;
                          SidebarPageItem? itemToActivate = null;

                          // 2. Try to restore the last selection if the feature is enabled
                          if (RememberLastSelection && _lastSelectedItem != null && _lastSelectedItem.IsEnabled)
                          {
                              // Ensure the item still exists in the current collection
                              if (ItemsSource.Contains( _lastSelectedItem ))
                              {
                                  itemToActivate = _lastSelectedItem;
                              }
                          }

                          // 3. Fallback to the first available page
                          itemToActivate ??= landingPage;

                          // 4. Fire the command
                          itemToActivate?.Activate();
                      }
                  }
                  else
                  {
                      // 1. CONTEXT INACTIVE: Hide the sidebar
                      this.Visibility = Visibility.Collapsed;

                      // 2. Store the current selection in memory before wiping it
                      if (SelectedItem is SidebarPageItem current)
                      {
                          _lastSelectedItem = current;
                          _lastSelectedItem.ResetContent();
                          current.DeSelect();
                      }

                      // 3. Wipe the active screen 
                      ActiveContent = null;
                      SelectedItem = null;
                  }
              } ).DisposeWith( disposables );

            //2.
            sidebarItems
                .WithLatestFrom( contextStateStream, (items, isActive) => new { Items = items, IsActive = isActive } )
                .Where( state => state.IsActive )
                .Take( 1 )
                .Select( state => state.Items.GetLandingPage() )
                .WhereNotNull()
                .Subscribe( item => item.Activate() )
                .DisposeWith( disposables );

            //3.
            this.WhenAnyObservable( x => x.RefreshSignal )
                .ObserveOn( RxApp.MainThreadScheduler )
                .Subscribe( _ =>
                {
                    // Check if we actually have a page currently selected
                    if (SelectedItem is SidebarPageItem currentItem)
                    {
                        currentItem.ResetContent();

                        if (currentItem.IsEnabled)
                        {
                            // rebuild
                            currentItem.BuildContentCommand.Execute().Subscribe();
                        }
                        else
                        {
                            var first = ItemsSource.GetLandingPage();
                            first?.Activate();
                        }
                    }
                } )
                .DisposeWith( disposables );

            //4.
            // Reactive stream listening to button clicks bubbling up from the template
            sidebarItems
                .Select( items => items.ToObservableChangeSet()
                                       .TransformMany( item => new[] { item }.Flatten().OfType<SidebarPageItem>() )
                                       .MergeMany( page => page.BuildContentCommand.IsExecuting
                                                               .Skip( 1 )
                                                               .Select( isExec => (Item: page, IsExecuting: isExec) )
                                                               )
                                       )
                .Switch()
                .ObserveOn( RxApp.MainThreadScheduler )
                .Subscribe( async state =>
                {
                    var item = state.Item;

                    if (state.IsExecuting)
                    {
                        // COMMAND STARTED: Update selection and show Skeleton UI
                        if (SelectedItem is SidebarPageItem previousItem && previousItem != item)
                        {
                            previousItem.DeSelect();
                            previousItem.ResetContent();
                        }

                        item.Select();
                        SelectedItem = item;

                        // Replace this with your actual Skeleton UserControl / ViewModel
                        ActiveContent = _skeletonViewModel is null ? "Loading Content..." : _skeletonViewModel;

                        await Task.Delay( 50 );
                    }
                    else
                    {
                        // COMMAND FINISHED: Swap skeleton for actual content
                        // Safety check: Only apply content if this item is STILL the selected one
                        // (Prevents old content from overriding if the user clicked another tab quickly)
                        if (item.Content != null && SelectedItem == item)
                        {
                            ActiveContent = item.Content;
                        }
                    }
                } )
                .DisposeWith( disposables );

        } );


    }


    public void NavigateTo(string titleContains, string? tagContains = null)
    {
        IEnumerable<SidebarItemBase> filter = ItemsSource.Flatten();
        if (!string.IsNullOrEmpty( tagContains ))
            filter = filter.Where( i => i.Tag is not null && i.Tag.Contains( titleContains, StringComparison.OrdinalIgnoreCase ) );

        var found = filter.FirstOrDefault( i => i.Title.Contains( titleContains, StringComparison.OrdinalIgnoreCase ) );

        found?.Activate();
    }

    public IEnumerable<SidebarItemBase> Find(string? titleContains = null, string? tagContains = null)
    {
        IEnumerable<SidebarItemBase> filter = ItemsSource.Flatten();
        if (!string.IsNullOrEmpty( tagContains ))
            filter = filter.Where( i => i.Tag is not null && i.Tag.Contains( tagContains, StringComparison.OrdinalIgnoreCase ) );

        if (!string.IsNullOrEmpty( titleContains ))
            filter = filter.Where( i => i.Title.Contains( titleContains, StringComparison.OrdinalIgnoreCase ) );

        return filter;
    }


    public void UpdateGroupFont(double fontsize,FontWeight? fontWeight = null)
    {
        foreach (var item in ItemsSource.Flatten())
        {
            if(item is SidebarGroup group)
            {
                item.FontSize = fontsize;
                if(fontWeight is not null) item.FontWeight = (FontWeight)fontWeight;
            }
        }
    }
    public void UpdateItemFont(double fontsize, FontWeight? fontWeight = null)
    {
        foreach (var item in ItemsSource.Flatten())
        {
            if (item is SidebarGroup) continue;
                        
            item.FontSize = fontsize;
            if (fontWeight is not null) item.FontWeight = (FontWeight)fontWeight;
 
        }
    }

}
