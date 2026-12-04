using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;

public sealed class ConditionAssignViewModelTests
{
    [Fact]
    public async Task AssignNeedsASelectedConditionAndShowsItsDescription()
    {
        var dialog = await OpenDialogAsync(new FakeConditionDialogs());
        var before = dialog.AssignCommand.CanExecute(null);

        dialog.SelectedCondition = dialog.Conditions[0];

        Assert.Equal((false, true, "Feels weak"), (before, dialog.AssignCommand.CanExecute(null), dialog.SelectedDescription));
    }

    [Fact]
    public async Task SuccessfulAssignmentClosesTheDialog()
    {
        var closed = false;
        var dialog = await OpenDialogAsync(new FakeConditionDialogs
        {
            OnAssign = async assign =>
            {
                assign.CloseRequested += (_, _) => closed = true;
                assign.SelectedCondition = assign.Conditions[0];
                await assign.AssignCommand.ExecuteAsync();
            }
        });

        Assert.Equal((true, true), (dialog.IsAssigned, closed));
    }

    [Fact]
    public async Task DeclinedAssignmentKeepsTheDialogOpenWithoutAnError()
    {
        var closed = false;
        var dialog = await OpenDialogAsync(new FakeConditionDialogs
        {
            ConfirmResult = false,
            OnAssign = async assign =>
            {
                assign.CloseRequested += (_, _) => closed = true;
                assign.SelectedCondition = assign.Conditions[0];
                await assign.AssignCommand.ExecuteAsync();
            }
        });

        Assert.Equal((false, false, false), (dialog.IsAssigned, closed, dialog.HasError));
    }

    [Fact]
    public async Task EmptyChoiceSaysHowToAddConditions()
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        var dialogs = new FakeConditionDialogs();
        var screen = await ConditionScreenViewModelTests.LoadedScreenAsync(api, dialogs);
        await ConditionScreenViewModelTests.SelectAsync(screen, 0);

        await screen.AssignCommand.ExecuteAsync();

        Assert.Equal("There are no conditions left to assign. Create one in the condition catalog.",
            dialogs.LastAssign!.Placeholder);
    }

    private static async Task<ConditionAssignViewModel> OpenDialogAsync(FakeConditionDialogs dialogs)
    {
        var api = new FakeConditionApi();
        api.AddCharacter("Kira");
        api.AddCondition("Fever", "Feels weak");
        var screen = await ConditionScreenViewModelTests.LoadedScreenAsync(api, dialogs);
        await ConditionScreenViewModelTests.SelectAsync(screen, 0);
        await screen.AssignCommand.ExecuteAsync();
        return dialogs.LastAssign!;
    }
}
