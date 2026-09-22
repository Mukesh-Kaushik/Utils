namespace Utils.Wpf.Controls.Sidebar;
using System.Reactive;

using System.Reactive.Linq;
using System.Windows;
using DynamicData;
using DynamicData.Binding;
using ReactiveUI;

// Base Class
public abstract class SidebarItemBase : ReactiveObject
{
    #region Loading prop

    // ReactiveUI helper to track if the command is running
    protected ObservableAsPropertyHelper<bool>? _isLoading;
    public bool IsLoading => _isLoading?.Value ?? false;

    private bool _enableLoadingEffect = true; // Default to true
    public bool EnableLoadingEffect
    {
        get => _enableLoadingEffect;
        set => this.RaiseAndSetIfChanged( ref _enableLoadingEffect, value );
    }
    #endregion

    private string _title = string.Empty;
    public string Title
    {
        get => _title;
        set => this.RaiseAndSetIfChanged( ref _title, value );
    }

    private bool _isEnabled = true;
    public bool IsEnabled
    {
        get => _isEnabled;
        set => this.RaiseAndSetIfChanged( ref _isEnabled, value );
    }

    private bool _isVisible = true;
    public bool IsVisible
    {
        get => _isVisible;
        set => this.RaiseAndSetIfChanged( ref _isVisible, value );
    }
    private bool _isSelected = false;
    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged( ref _isSelected, value );
    }

    #region Appearance

    private double _fontSize = 12;
    public double FontSize
    {
        get => _fontSize;
        set => this.RaiseAndSetIfChanged( ref _fontSize, value );
    }
    private FontWeight _fontWeight = FontWeights.Normal;
    public FontWeight FontWeight
    {
        get => _fontWeight;
        set => this.RaiseAndSetIfChanged( ref _fontWeight, value );
    }

    #endregion

    public string? Tag { get; init; }
    public bool IsLandingPage { get; init; }


    #region Methods
    public void Enable()=> this.IsEnabled = true;
    public void Disable()=> this.IsEnabled = false;
    public void Select()=> this.IsSelected = IsEnabled;
    public void DeSelect()=> this.IsSelected = false;
    #endregion
}
// Expander Group
public class SidebarGroup : SidebarItemBase
{
    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => this.RaiseAndSetIfChanged( ref _isExpanded, value );
    }

    public SidebarGroup()
    {
        Items = [];
        this.WhenAnyValue( v => v.Items )
            .Select( items => items.ToObservableChangeSet() )
            .Switch()
            .MergeMany( child => child.Changed.Select( _ => child ) )
            .Subscribe( child => OnChildStateChanged?.Invoke( child ) );

        ToggleSubGroupExpandCollapse = ReactiveCommand.Create( () =>
        {
            bool? firstState = null;
            foreach (var item in Items.Flatten())
            {
                if (item is not SidebarGroup group) continue;

                if (firstState is null)
                    firstState = !group.IsExpanded;

                group.IsExpanded = firstState.Value;
            }
        } );

    }
    public ObservableCollectionExtended<SidebarItemBase> Items { get; }

    public Action<SidebarItemBase> OnChildStateChanged { get; init; }


    public ReactiveCommand<Unit, Unit> ToggleSubGroupExpandCollapse { get; }


}

// Clickable Item
public class SidebarActionItem : SidebarItemBase
{
    public SidebarActionItem()
    {
        // Wire up the command's executing state to our IsLoading property
        var isActionExecuting = this.WhenAnyValue( x => x.ActionCommand )
                         .Select( cmd => cmd != null ? cmd.IsExecuting : Observable.Return( false ) )
                         .Switch();
        var isEffectEnabled = this.WhenAnyValue( x => x.EnableLoadingEffect );

        Observable.CombineLatest(
            isActionExecuting,
            isEffectEnabled,
            (isExecuting, isEnabled) => isExecuting && isEnabled )
                  .ToProperty( this, x => x.IsLoading, out _isLoading );
    }
    private ReactiveCommand<SidebarActionItem?, Unit>? _actionCommand;
    public ReactiveCommand<SidebarActionItem?, Unit>? ActionCommand
    {
        get => _actionCommand;
        init => this.RaiseAndSetIfChanged( ref _actionCommand, value );
    }
}
public class SidebarPageItem : SidebarItemBase
{
    public SidebarPageItem()
    {
        #region CanBuild Decision Making

        var userCanBuild = CanBuildContent ?? Observable.Return( true );
        var isEnabledStream = this.WhenAnyValue( x => x.IsEnabled );
        var combinedCanExecute = isEnabledStream
            .CombineLatest( userCanBuild, (isEnabled, userCanBuild) => isEnabled && userCanBuild )
            .DistinctUntilChanged();

        #endregion

        #region 1.0
        //BuildContentCommand = ReactiveCommand.CreateFromTask( async () =>
        //{
        //    await Task.Delay( 100 );

        //    if (!IsEnabled || Content is object) return;

        //    if (BuildContentFunc is not null)
        //    {
        //        var output = BuildContentFunc();

        //        Content = (output is Task<object?> task) ? await task : output;
        //    }

        //    if (Content is null)
        //        Content = "No Content";

        //}, combinedCanExecute );

        #endregion
        #region 2.0
        BuildContentCommand = ReactiveCommand.CreateFromObservable( () =>
        {
            return Observable.StartAsync( async (ct) =>
            {

                try
                {
                    await Task.Delay( 100, ct );

                    if (!IsEnabled || Content is object) return Content;

                    object? finalOutput = null;
                    if (BuildContentFunc is not null)
                    {
                        var output = BuildContentFunc(ct);

                        finalOutput = (output is Task<object?> task) ? await task : output;
                    }

                    return finalOutput;
                }
                catch (OperationCanceledException)
                {
                    // The user clicked away! The task was safely aborted.
                    return null;
                }

            } )
            .TakeUntil( this.WhenAnyValue( x => x.IsSelected ).Skip( 1 ).Where( isSelected => isSelected == false ) )
            .ObserveOn( RxApp.MainThreadScheduler )
            .Do( result =>
            {
                Content = result ?? "No Content";
            } )
            .Select( _ => Unit.Default );

        }, combinedCanExecute );
        #endregion



        var isEffectEnabled = this.WhenAnyValue( x => x.EnableLoadingEffect );

        // Wire up the command's executing state to our IsLoading property
        _isLoading = Observable.CombineLatest(
            BuildContentCommand.IsExecuting,
            isEffectEnabled, (isExecuting, isEnabled) => isExecuting && isEnabled )
            .ToProperty( this, x => x.IsLoading );


    }

    private object? _content;
    public object? Content
    {
        get => _content;
        private set => this.RaiseAndSetIfChanged( ref _content, value );
    }

    public void ResetContent()
    {
        if (Content is IDisposable disposable)
            disposable.Dispose();

        Content = null;
    }
    public Func<CancellationToken, object?>? BuildContentFunc { get; init; }
    public IObservable<bool>? CanBuildContent { get; init; }
    public ReactiveCommand<Unit, Unit> BuildContentCommand { get; }
}
