using DynamicData.Binding;
using LittleBigMouse.DisplayLayout.Monitors;
using LittleBigMouse.Plugins;
using LittleBigMouse.Ui.Avalonia.Main;
using LittleBigMouse.Ui.Avalonia.Options;
using Xunit;

namespace LittleBigMouse.Ui.Avalonia.Tests;

public class AlgorithmChoiceTests
{
    static LbmOptionsViewModel NewOptionsViewModel() =>
        new(new FakeProcessesCollector(), new FakeMainService(), new FakeDaemon());

    [Fact]
    public void DiagonalCrossingToggleWritesSupportedWireValues()
    {
        var model = new LbmOptions { Saved = true };
        using var vm = NewOptionsViewModel();
        vm.Model = model;

        Assert.False(vm.DiagonalCrossingEnabled);
        vm.DiagonalCrossingEnabled = true;
        Assert.True(vm.DiagonalCrossingEnabled);
        Assert.Equal("Cross", model.Algorithm);
        Assert.False(model.Saved);

        vm.DiagonalCrossingEnabled = false;
        Assert.False(vm.DiagonalCrossingEnabled);
        Assert.Equal("Strait", model.Algorithm);
    }

    [Theory]
    [InlineData("Cross")]
    [InlineData("CornerCrossing")]
    public void SavedCornerCrossingTurnsOnTheToggle(string algorithm)
    {
        using var vm = NewOptionsViewModel();
        vm.Model = new LbmOptions { Algorithm = algorithm };

        Assert.True(vm.DiagonalCrossingEnabled);
        vm.Model.Algorithm = "Strait";
        Assert.False(vm.DiagonalCrossingEnabled);
    }

    [Fact]
    public async Task TouchscreenSelectionChangesTheSavedIds()
    {
        var model = new LbmOptions { TouchAllDisplays = false };
        using var vm = NewOptionsViewModel();
        vm.Model = model;
        await WaitForRows(vm, false);
        Assert.Single(vm.TouchDisplays);
        Assert.False(vm.TouchDisplays[0].Selected);
        model.Saved = true;
        vm.TouchDisplays[0].Selected = true;
        Assert.Equal("SRC1", model.TouchDisplayIds);
        Assert.False(model.Saved);
        await WaitForRows(vm, true);
        vm.TouchDisplays[0].Selected = false;
        Assert.Equal("", model.TouchDisplayIds);
        await WaitForRows(vm, false);
        model.TouchDisplayIds = "SRC1";
        await WaitForRows(vm, true);
        Assert.True(vm.TouchDisplays[0].Selected);
        Assert.Equal(model.TouchOverrideModifier, vm.SelectedTouchModifier?.Id);
        vm.SelectedTouchModifier = vm.TouchModifierList.Single(e => e.Id == "Shift");
        Assert.Equal("Shift", model.TouchOverrideModifier);
    }

    static async Task WaitForRows(LbmOptionsViewModel vm, bool selected)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            // The production view rebuilds its collection on the UI scheduler.
            // A headless test must await that dispatch before inspecting rows.
            if (vm.TouchDisplays.FirstOrDefault()?.Selected == selected) return;
            await Task.Delay(10);
        }
        Assert.True(false, "Touchscreen rows did not finish updating");
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(275, 275)]
    [InlineData(9999, 5000)]
    public void FocusDelayIsClampedAndMarksOptionsUnsaved(int delay, int expected)
    {
        var model = new LbmOptions { Saved = true };
        model.FocusRestoreDelay = delay;
        Assert.Equal(expected, model.FocusRestoreDelay);
        Assert.False(model.Saved);
    }

    [Fact]
    public void DisposedOptionsAndDisplayRowsAreCollectibleWithServicesStillAlive()
    {
        var daemon = new FakeDaemon();
        var main = new FakeMainService();
        var collector = new FakeProcessesCollector();
        var references = new List<WeakReference>();
        for (var i = 0; i < 100; i++)
            references.AddRange(CreateAndDisposeOptions(daemon, main, collector));

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(daemon.HasSubscribers);
        Assert.All(references, reference => Assert.False(reference.IsAlive));
        GC.KeepAlive(daemon);
        GC.KeepAlive(main);
        GC.KeepAlive(collector);
    }

    [Fact]
    public void StylusOptInMarksOptionsUnsavedWithoutEnablingOtherFeatures()
    {
        var model = new LbmOptions { Saved = true };
        Assert.False(model.StylusMouseIndependent);
        model.StylusMouseIndependent = true;
        Assert.False(model.Saved);
        Assert.False(model.TouchMouseIndependent);
        Assert.False(model.RestoreKeyboardFocus);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static WeakReference[] CreateAndDisposeOptions(FakeDaemon daemon, FakeMainService main,
        FakeProcessesCollector collector)
    {
        var model = new LbmOptions();
        var vm = new LbmOptionsViewModel(collector, main, daemon) { Model = model };
        Assert.True(SpinWait.SpinUntil(() => vm.TouchDisplays.Count == 1, 2000));
        var firstRow = new WeakReference(vm.TouchDisplays[0]);
        // Exercise replacement of row callbacks while the options remain open.
        for (var i = 0; i < 20; i++) model.TouchDisplayIds = i % 2 == 0 ? "SRC1" : "";
        var references = new[] { new WeakReference(vm), new WeakReference(model), firstRow };
        vm.Dispose();
        return references;
    }

    sealed class FakeProcessesCollector : IProcessesCollector
    {
        public ObservableCollectionExtended<string> SeenProcesses { get; } = [];
        public void AddProcess(string process) => SeenProcesses.Add(process);
    }

    sealed class FakeMainService : IMainService
    {
        public IMonitorsLayout MonitorsLayout { get; set; } =
            MainServiceFakes.NewLayout(new ILayoutOptions.Design());

        public bool LivePreview { get; set; }

        public void UpdateLayout() { }
        public void ReloadSystemLayout() { }
        public Task StartNotifierAsync() => Task.CompletedTask;
        public Task ShowControlAsync() => Task.CompletedTask;
        public void AddControlPlugin(Action<IMainPluginsViewModel>? action) { }
    }
}
