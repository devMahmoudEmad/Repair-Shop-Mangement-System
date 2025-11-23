using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class DailyReportsViewModel : ResponsiveViewModelBase, INavigationAware
{
    private readonly IDailyReportRepository _repo;

    public DailyReportsViewModel(IDailyReportRepository repo)
    {
        _repo = repo;
        Reports = new ObservableCollection<DailyFinancialReport>();
    }

    public ObservableCollection<DailyFinancialReport> Reports { get; }

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        await ExecuteWithLoadingAsync(async _ =>
        {
            Reports.Clear();
            // Ensure today's report exists
            var today = DateTime.Today;
            var hasToday = await _repo.GetByDateAsync(today) != null;
            if (!hasToday)
            {
                try { await _repo.GenerateForDateAsync(today); }
                catch (Exception ex) { Log.Warning(ex, "Failed to generate today's daily report"); }
            }

            var all = await _repo.GetAllAsync();

            // If no reports exist, try generating last 30 days then reload
            var hasAny = false;
            foreach (var r in all)
            {
                Reports.Add(r);
                hasAny = true;
            }

            if (!hasAny)
            {
                Log.Information("No daily reports found. Generating last 30 days.");
                for (int i = 0; i <= 30; i++)
                {
                    try { await _repo.GenerateForDateAsync(DateTime.Today.AddDays(-i)); }
                    catch (Exception ex) { Log.Warning(ex, "Failed to generate daily report for day offset {Offset}", i); }
                }

                Reports.Clear();
                all = await _repo.GetAllAsync();
                foreach (var r in all) Reports.Add(r);
            }
        }, "تحميل التقارير اليومية", showSuccessMessage: false);
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;
}