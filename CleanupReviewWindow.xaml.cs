using System.Windows;
using NexaUninstaller.Models;

namespace NexaUninstaller;

public partial class CleanupReviewWindow : Window
{
    private readonly IReadOnlyList<CleanupCandidate> _candidates;

    public CleanupReviewWindow(IReadOnlyList<CleanupCandidate> candidates, bool forcedCleanup = false)
    {
        InitializeComponent();
        _candidates = candidates;
        CandidateGrid.ItemsSource = candidates;
        if (forcedCleanup)
        {
            Title = "Review forced-cleanup candidates";
            ReviewTitle.Text = "Review forced-cleanup candidates";
            ReviewDescription.Text = "Candidates start unchecked. Registered paths are evidence, not proof; shared locations may also contain data used by other programs.";
        }
    }

    public IReadOnlyList<CleanupCandidate> SelectedCandidates
        => _candidates.Where(candidate => candidate.IsSelected).ToArray();

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        CandidateGrid.CommitEdit();
        CandidateGrid.CommitEdit();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
