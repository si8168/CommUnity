namespace CommUnity.Views;

public partial class ProfilePage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public ProfilePage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        BindUserProfile();
    }

    private void BindUserProfile()
    {
        var user = UserSession.CurrentUser;
        if (user is null)
        {
            GuestBannerCard.IsVisible = true;
            SignedInContainer.IsVisible = false;
            return;
        }

        GuestBannerCard.IsVisible = false;
        SignedInContainer.IsVisible = true;

        var name = string.IsNullOrWhiteSpace(user.Username) ? user.Email.Split('@')[0] : user.Username;
        HeaderUsernameLabel.Text = name;
        HeaderEmailLabel.Text = user.Email;
        AvatarInitialsLabel.Text = char.ToUpperInvariant(name[0]).ToString();
        RoleBadgeLabel.Text = UserSession.RoleDisplayName;
        MemberSinceLabel.Text = $"Joined {user.DateCreated.ToLocalTime():MMM yyyy}";

        UsernameEntry.Text = user.Username;
        EmailEntry.Text = user.Email;
        CurrentPasswordEntry.Text = string.Empty;
        NewPasswordEntry.Text = string.Empty;

        RolePermissionsLabel.Text = UserSession.IsAdmin
            ? "Full Administrator access: manage users, assign roles, moderate content, and manage community reports & tasks."
            : UserSession.IsVolunteerOrOrganizer
                ? "Organizer / Volunteer access: create, claim, and complete community volunteer tasks in addition to all standard resident features."
                : "Standard Resident access: submit neighborhood reports, vote on issues, request care assistance, message neighbors, and view volunteer boards.";
    }

    private async void OnSaveProfileClicked(object sender, EventArgs e)
    {
        if (UserSession.CurrentUser is null)
            return;

        var newUsername = UsernameEntry.Text?.Trim() ?? string.Empty;
        var currentPwd = CurrentPasswordEntry.Text ?? string.Empty;
        var newPwd = NewPasswordEntry.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(newUsername))
        {
            await DisplayAlert("Name required", "Display name cannot be empty.", "OK");
            return;
        }

        if (!string.IsNullOrWhiteSpace(newPwd) && string.IsNullOrWhiteSpace(currentPwd))
        {
            await DisplayAlert("Current password required", "Enter your current password to set a new password.", "OK");
            return;
        }

        SaveProfileButton.IsEnabled = false;
        try
        {
            var updated = await _databaseService.UpdateProfileAsync(
                newUsername,
                string.IsNullOrWhiteSpace(currentPwd) ? null : currentPwd,
                string.IsNullOrWhiteSpace(newPwd) ? null : newPwd);

            if (updated is not null)
            {
                UserSession.UpdateCurrentUser(updated);
                BindUserProfile();
            }

            await DisplayAlert("Profile updated", "Your profile changes have been saved.", "OK");
        }
        catch (InvalidOperationException ex)
        {
            await DisplayAlert("Update failed", ex.Message, "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Connection error", "Could not reach the server to save your profile.", "OK");
        }
        finally
        {
            SaveProfileButton.IsEnabled = true;
        }
    }

    private async void OnSignInClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//LoginPage");

    private async void OnSignOutClicked(object sender, EventArgs e)
    {
        await _databaseService.SignOutAsync();
        UserSession.SignOut();
        await Shell.Current.GoToAsync("//LoginPage");
    }
}