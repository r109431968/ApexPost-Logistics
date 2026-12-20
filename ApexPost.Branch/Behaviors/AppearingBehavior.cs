using System.Windows.Input;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// Runs a ViewModel command when the page appears: &lt;behaviors:AppearingBehavior Command="{Binding LoadCommand}" /&gt;.
/// This keeps "load the data when the page is shown" out of the code-behind. A behavior does not inherit the page's
/// BindingContext by itself, so it follows the page's BindingContext here.
/// </summary>
public sealed class AppearingBehavior : Behavior<Page>
{
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(AppearingBehavior));

    private Page? _page;

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttachedTo(Page bindable)
    {
        base.OnAttachedTo(bindable);
        _page = bindable;
        BindingContext = bindable.BindingContext;
        bindable.BindingContextChanged += OnPageBindingContextChanged;
        bindable.Appearing += OnPageAppearing;
    }

    protected override void OnDetachingFrom(Page bindable)
    {
        bindable.Appearing -= OnPageAppearing;
        bindable.BindingContextChanged -= OnPageBindingContextChanged;
        _page = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnPageBindingContextChanged(object? sender, EventArgs e) => BindingContext = _page?.BindingContext;

    private void OnPageAppearing(object? sender, EventArgs e)
    {
        if (Command?.CanExecute(null) == true)
            Command.Execute(null);
    }
}
