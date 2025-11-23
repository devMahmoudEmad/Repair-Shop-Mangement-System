using Avalonia.Controls;
using Avalonia.Controls.Templates;
using AbuEishaRepairShop.Desktop.ViewModels;
using System;

namespace AbuEishaRepairShop.Desktop;

public class ViewLocator : IDataTemplate
{
    public Control? Build(object? data)
    {
        if (data is null)
            return new TextBlock { Text = "ViewLocator: Data is null" };

        // Map ViewModels namespace/class name to corresponding Views type
        var vmType = data.GetType();
        var fullName = vmType.FullName!;
        // First, switch namespace from .ViewModels. to .Views.
        var name = fullName.Replace(".ViewModels.", ".Views.", StringComparison.Ordinal)
                           .Replace("ViewModel", "View", StringComparison.Ordinal);
        // Resolve the view type from the same assembly as the view model to avoid Type.GetType nulls
        var viewModelAssembly = vmType.Assembly;
        var type = viewModelAssembly.GetType(name) ?? Type.GetType(name);

        if (type != null)
        {
            try
            {
                var control = (Control)Activator.CreateInstance(type)!;

                // Explicitly set DataContext - this was the key fix!
                control.DataContext = data;

                return control;
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "Failed to create view for {ViewType}", type.FullName);
                return new TextBlock { Text = $"View error: {type.Name}: {ex.Message}" };
            }
        }

        return new TextBlock { Text = "Not Found: " + name };
    }

    public bool Match(object? data)
    {
        return data is ViewModelBase;
    }
}
