using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;
using SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;
using SciFiLarpNetwork.Management.Views.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.Tests.Views;

/// <summary>The list control clears its selection when its rows are replaced, so the kept selection is checked in a real list.</summary>
public sealed class WorkbenchProductWindowTests
{
    [Fact]
    public Task LiveReloadKeepsTheRowsStillWaitingSelected() => AvaloniaUi.Run(async () =>
    {
        var api = WorkbenchProductScreenViewModelTests.ApiWithThreeWaiting();
        var (window, list) = await ShowAsync(api);
        list.SelectAll();
        api.Products[0].State = "printed";

        await api.AnnounceAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Product 2"], list.SelectedItems!.OfType<WorkbenchProductListItem>().Select(product => product.ProductName));
        window.Close();
    });

    [Fact]
    public Task RowsSelectedInTheListCanBePrinted() => AvaloniaUi.Run(async () =>
    {
        var api = WorkbenchProductScreenViewModelTests.ApiWithThreeWaiting();
        var (window, list) = await ShowAsync(api);
        list.SelectAll();

        await ((WorkbenchProductScreenViewModel)window.DataContext!).PrintCommand.ExecuteAsync();

        Assert.Equal(2, api.Sent("print-products").Single().GetProperty("productIds").GetArrayLength());
        window.Close();
    });

    private static async Task<(Window, ListBox)> ShowAsync(FakeWorkbenchProductApi api)
    {
        var screen = new WorkbenchProductScreenViewModel(api, new JsonLocalizer(), new FakeWorkbenchProductDialogs(),
            "http://localhost/api", "en", FakeWorkbenchProductApi.ProductsHref);
        await screen.LoadAsync();
        var window = new Window { Width = 1080, Height = 720, DataContext = screen, Content = new WorkbenchProductScreenView() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, window.GetVisualDescendants().OfType<ListBox>().Single());
    }
}
