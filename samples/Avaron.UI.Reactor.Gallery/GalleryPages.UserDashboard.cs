using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal static partial class GalleryPages
{
    private sealed record GalleryUser(
        string ImageId,
        string FirstName,
        string LastName,
        string Company,
        string Address,
        int Age,
        DateTime DateOfJoining,
        bool IsNewGraduate)
    {
        public string Name => (FirstName + " " + LastName).Trim();
    }

    private sealed record GalleryUserDashboardState(
        IReadOnlyList<GalleryUser> Users,
        int SelectedIndex,
        bool IsEditing,
        bool IsSaved,
        string DeletedName,
        GalleryUser? EditableUser)
    {
        public static GalleryUserDashboardState Initial { get; } = new(
            GenerateGalleryUsers(), -1, false, false, string.Empty, null);
    }

    private static Element AlignedUserDashboardPage(
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var state = demoState.Get("UserDashboardPage", "state", GalleryUserDashboardState.Initial);
        var selectedIndex = state.SelectedIndex >= 0 && state.SelectedIndex < state.Users.Count
            ? state.SelectedIndex
            : -1;
        var selectedUser = selectedIndex >= 0 ? state.Users[selectedIndex] : null;
        var editableUser = state.EditableUser ?? selectedUser;

        void Update(GalleryUserDashboardState next) => changeDemo("UserDashboardPage", "state", next);
        void UpdateEditable(Func<GalleryUser, GalleryUser> update)
        {
            if (editableUser is not null)
            {
                Update(state with { EditableUser = update(editableUser), IsSaved = false });
            }
        }

        var userItems = state.Users.Select((user, index) => WpfNativeControlBuilder.Create<System.Windows.Controls.ListViewItem>(
            properties:
            [
                Set("AutomationProperties.Name", user.Name),
                Set(nameof(System.Windows.Controls.ListViewItem.IsSelected), selectedIndex == index),
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("DefaultListViewItemStyle"))
            ],
            children:
            [
                Grid(
                    [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                    [GridLength.Auto, GridLength.Auto],
                    UserAvatar(user, 32).Margin(new Thickness(6)).GridCell(0, 0, rowSpan: 2),
                    Text(user.Name, 14, foreground: palette.Text)
                        .Margin(new Thickness(12, 6, 0, 0))
                        .GridCell(0, 1),
                    OpacityText(user.Company, 12, palette.Text, 0.8)
                        .Margin(new Thickness(12, 0, 0, 6))
                        .GridCell(1, 1))
                .Margin(new Thickness(8, 0, 8, 0))
            ])).Cast<Element?>().ToArray();

        var userList = WpfNativeControlBuilder.Create<System.Windows.Controls.ListView>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 300d),
                Set(nameof(System.Windows.Controls.Control.Background), ThemeBrush("CardBackgroundFillColorDefaultBrush", palette.Surface)),
                Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selectedIndex),
                Set(nameof(System.Windows.Controls.ListBox.SelectionMode), SelectionMode.Single),
                Set("AutomationProperties.Name", "Users")
            ],
            children: userItems,
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.ListView, RoutedEventArgs>("Loaded", (control, _) =>
                {
                    control.SelectedIndex = selectedIndex;
                    if (selectedIndex < 0)
                    {
                        control.UpdateLayout();
                        if (control.ItemContainerGenerator.ContainerFromIndex(0) is System.Windows.Controls.ListViewItem firstItem)
                        {
                            firstItem.Focus();
                        }
                    }
                }),
                WpfNativeControlBuilder.On<System.Windows.Controls.ListView, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                {
                    var nextIndex = control.SelectedIndex;
                    if (nextIndex == selectedIndex)
                    {
                        return;
                    }

                    var nextUser = nextIndex >= 0 && nextIndex < state.Users.Count ? state.Users[nextIndex] : null;
                    Update(state with
                    {
                        SelectedIndex = nextIndex,
                        EditableUser = nextUser,
                        IsEditing = false,
                        IsSaved = false,
                        DeletedName = string.Empty
                    });
                })
            ]);

        var addUser = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("AccentButtonStyle")),
                Set(nameof(System.Windows.Controls.ContentControl.Content), "Add New User"),
                Set("AutomationProperties.Name", "Add New User"),
                Set(nameof(FrameworkElement.Margin), new Thickness(10)),
                Set(nameof(System.Windows.Controls.Control.HorizontalAlignment), HorizontalAlignment.Center)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                {
                    var user = new GalleryUser("91", "New User", string.Empty, string.Empty, string.Empty, 21, DateTime.Today, false);
                    var users = state.Users.Append(user).ToArray();
                    Update(state with
                    {
                        Users = users,
                        SelectedIndex = users.Length - 1,
                        IsEditing = true,
                        IsSaved = false,
                        DeletedName = string.Empty,
                        EditableUser = user
                    });
                })
            ]);

        var userListGrid = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            userList.GridCell(0, 0),
            addUser.GridCell(1, 0));

        Element userDetails = Border(null);
        if (selectedUser is not null && editableUser is not null)
        {
            var userHeader = HStack(0,
                    UserAvatar(selectedUser, 96).Margin(new Thickness(12)),
                    VStack(0,
                        Text(selectedUser.Name, 24, foreground: palette.Text),
                        Text(selectedUser.Company, 16, foreground: palette.Text))
                        .VerticalAlignment(VerticalAlignment.Center))
                .Margin(new Thickness(20, 10, 20, 10));

            var firstName = UserTextBox("First Name", editableUser.FirstName, state.IsEditing, palette,
                value => UpdateEditable(user => user with { FirstName = value }));
            var lastName = UserTextBox("Last Name", editableUser.LastName, state.IsEditing, palette,
                value => UpdateEditable(user => user with { LastName = value }));
            var company = UserTextBox("Company", editableUser.Company, state.IsEditing, palette,
                value => UpdateEditable(user => user with { Company = value }));
            var address = UserTextBox("Address", editableUser.Address, state.IsEditing, palette,
                value => UpdateEditable(user => user with { Address = value }));

            var nameFields = Grid(
                [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto],
                UserField("First Name", firstName, new Thickness(0, 0, 10, 0), palette).GridCell(0, 0),
                UserField("Last Name", lastName, new Thickness(0), palette).GridCell(0, 1));

            var ageHeader = Grid(
                [GridLength.Auto, GridLength.Auto],
                [GridLength.Auto],
                UserLabel("Age", palette).GridCell(0, 0),
                Text(editableUser.Age.ToString(), 14, foreground: palette.Text)
                    .Margin(new Thickness(10, 0, 0, 0))
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 1));
            var ageSlider = WpfNativeControlBuilder.Create<System.Windows.Controls.Slider>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.Minimum), 21d),
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.Maximum), 62d),
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.Value), (double)editableUser.Age),
                    Set(nameof(System.Windows.Controls.Slider.IsSnapToTickEnabled), true),
                    Set(nameof(System.Windows.Controls.Slider.TickFrequency), 1d),
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.IsEnabled), state.IsEditing),
                    Set("AutomationProperties.Name", $"Age {editableUser.Age} years"),
                    Set(nameof(FrameworkElement.Margin), new Thickness(0, 5, 0, 15))
                ],
                events:
                [
                WpfNativeControlBuilder.On<System.Windows.Controls.Slider, RoutedPropertyChangedEventArgs<double>>("ValueChanged", (control, _) =>
                        UpdateEditable(user => user with { Age = (int)control.Value }))
                ]);

            var datePicker = WpfNativeControlBuilder.Create<System.Windows.Controls.DatePicker>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.DatePicker.SelectedDate), editableUser.DateOfJoining),
                    Set(nameof(System.Windows.Controls.Control.IsEnabled), state.IsEditing),
                    Set("AutomationProperties.Name", "Date of Joining"),
                    Set(nameof(FrameworkElement.Margin), new Thickness(0, 5, 0, 15))
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.DatePicker, SelectionChangedEventArgs>("SelectedDateChanged", (control, _) =>
                    {
                        if (control.SelectedDate is { } date)
                        {
                            UpdateEditable(user => user with { DateOfJoining = date.Date });
                        }
                    })
                ]);

            var graduateCheckBox = WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), string.Empty),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), editableUser.IsNewGraduate),
                    Set(nameof(System.Windows.Controls.Control.IsEnabled), state.IsEditing),
                    Set("AutomationProperties.Name", "Is user a new graduate ?")
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                        UpdateEditable(user => user with { IsNewGraduate = control.IsChecked == true }))
                ]);

            var graduateRow = HStack(10,
                    UserLabel("Is user a new graduate ?", palette),
                    graduateCheckBox.VerticalAlignment(VerticalAlignment.Center))
                .Margin(new Thickness(0, 5, 0, 15));

            var editButton = UserActionButton("Edit", () => Update(state with
            {
                IsEditing = true,
                IsSaved = false,
                EditableUser = selectedUser with { }
            }), palette, primary: false, isVisible: !state.IsEditing);
            var deleteButton = UserActionButton("Delete", () =>
            {
                var users = state.Users.ToList();
                users.RemoveAt(selectedIndex);
                var nextIndex = users.Count == 0
                    ? -1
                    : selectedIndex >= users.Count ? users.Count - 1 : selectedIndex;
                var nextUser = nextIndex >= 0 ? users[nextIndex] : null;
                Update(state with
                {
                    Users = users,
                    SelectedIndex = nextIndex,
                    IsEditing = false,
                    IsSaved = false,
                    DeletedName = selectedUser.Name,
                    EditableUser = nextUser
                });
            }, palette, primary: false, isVisible: !state.IsEditing);
            var saveButton = UserActionButton("Save", () =>
            {
                if (state.EditableUser is null)
                {
                    return;
                }

                var users = state.Users.ToArray();
                if (selectedIndex < 0 || selectedIndex >= users.Length)
                {
                    return;
                }

                users[selectedIndex] = state.EditableUser;
                Update(state with
                {
                    Users = users,
                    IsEditing = false,
                    IsSaved = true,
                    DeletedName = string.Empty,
                    EditableUser = users[selectedIndex]
                });
            }, palette, primary: false, isVisible: state.IsEditing);
            var cancelButton = UserActionButton("Cancel", () => Update(state with
            {
                IsEditing = false,
                EditableUser = selectedUser,
                IsSaved = false
            }), palette, primary: false, isVisible: state.IsEditing);

            var status = state.IsSaved
                ? Text("Saved!", 14, foreground: palette.Text).VerticalAlignment(VerticalAlignment.Center)
                : string.IsNullOrEmpty(state.DeletedName)
                    ? null
                    : Text("User " + state.DeletedName + " Deleted!", 14, foreground: palette.Text)
                        .VerticalAlignment(VerticalAlignment.Center);
            var actionRow = HStack(4,
                    status,
                    editButton,
                    deleteButton,
                    saveButton,
                    cancelButton)
                .HorizontalAlignment(HorizontalAlignment.Right);

            var formContent = VStack(0,
                    nameFields,
                    UserField("Company", company, new Thickness(0), palette),
                    UserField("Address", address, new Thickness(0), palette),
                    ageHeader,
                    ageSlider,
                    UserLabel("Date of Joining", palette),
                    datePicker,
                    graduateRow,
                    actionRow)
                .Margin(new Thickness(20, 0, 20, 0));

            var form = WpfNativeControlBuilder.Create<System.Windows.Controls.ScrollViewer>(
                properties: [Set(nameof(System.Windows.Controls.ScrollViewer.Focusable), false)],
                children: [formContent]);

            userDetails = Grid(
                [new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                userHeader.GridCell(0, 0),
                Border(form, padding: new Thickness(20, 10, 20, 10)).GridCell(1, 0));
        }

        return Grid(
            [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            [new GridLength(280), new GridLength(2, GridUnitType.Star)],
            userListGrid.GridCell(0, 0, rowSpan: 2),
            userDetails.GridCell(0, 1, rowSpan: 2));
    }

    private static Element UserField(string label, Element control, Thickness margin, GalleryPalette palette) =>
        VStack(0,
                UserLabel(label, palette),
                control.Margin(new Thickness(0, 5, 0, 15)))
            .Margin(margin);

    private static Element UserLabel(string label, GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), label),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.SemiBold),
                Set(nameof(System.Windows.Controls.TextBlock.Opacity), 0.8)
            ]);

    private static Element UserTextBox(
        string automationName,
        string value,
        bool isEditing,
        GalleryPalette palette,
        Action<string> onChange) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), value),
                Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), !isEditing),
                Set(nameof(System.Windows.Controls.Control.Margin), new Thickness(0, 5, 0, 15)),
                Set("AutomationProperties.Name", automationName)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.TextBox, TextChangedEventArgs>("TextChanged", (control, _) =>
                {
                    if (!StringComparer.Ordinal.Equals(control.Text, value))
                    {
                        onChange(control.Text);
                    }
                })
            ]);

    private static Element UserAvatar(GalleryUser user, double size)
    {
        var image = LoadImage($"Assets/UserDashboard/{user.ImageId}-100x100.jpg");
        Brush fill = image is null
            ? GalleryPalette.For(GalleryPalette.IsSystemDarkTheme).Accent
            : new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        if (fill.CanFreeze)
        {
            fill.Freeze();
        }

        return WpfNativeControlBuilder.Create<System.Windows.Shapes.Ellipse>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), size),
                Set(nameof(System.Windows.FrameworkElement.Height), size),
                Set(nameof(System.Windows.Shapes.Shape.Fill), fill),
                Set("AutomationProperties.Name", user.Name)
            ]);
    }

    private static Element UserActionButton(
        string label,
        Action onClick,
        GalleryPalette palette,
        bool primary,
        bool isVisible)
    {
        var styleKey = primary ? "AccentButtonStyle" : "DefaultButtonStyle";
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource(styleKey)),
                    Set(nameof(System.Windows.Controls.ContentControl.Content), label),
                    Set(nameof(UIElement.Visibility), isVisible ? Visibility.Visible : Visibility.Collapsed),
                    Set(nameof(FrameworkElement.Margin), new Thickness(10)),
                    Set("AutomationProperties.Name", label)
                ],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .VerticalAlignment(VerticalAlignment.Center);
    }

    private static IReadOnlyList<GalleryUser> GenerateGalleryUsers()
    {
        var random = new Random(771);
        var users = new List<GalleryUser>();
        var imageIds = new[] { "64", "65", "91", "103", "177", "334", "338", "342", "349", "366", "367", "373", "375", "378", "399", "447", "453", "473", "469", "505" };
        var firstNames = new[] { "John", "Winston", "Adrianna", "Spencer", "Phoebe", "Lucas", "Carl", "Marissa", "Brandon", "Antoine", "Arielle" };
        var lastNames = new[] { "Doe", "Tapia", "Cisneros", "Lynch", "Munoz", "Marsh", "Hudson", "Bartlett", "Gregory", "Banks", "Hood", "Fry", "Carroll" };
        var companies = new[] { "Luminary Nexus", "CrestWave Dynamics", "Horizon Ventures", "Sapphire Pulse Technologies", "EmberLight Industries", "StellarEdge Ventrues" };
        var addresses = new[]
        {
            "Room 1450, 9819 Rutledge Parkway, Saint Louis, Missouri, United States",
            "18th Floor, 3631 Manitowish Point, Mobile, Alabama, United States",
            "Apt 1145, Kansas, United States",
            "PO Box 54647, 252 Derek Way, Flushing, New York, United States",
            "Apt 687, 47182 Superior Avenue, Kansas City, Missouri,",
            "20th Floor, 5524 Badeau Pass, Glendale, Arizona, United States",
            "Room 1121, 9 Kipling Terrace, Winston Salem, North Carolina, United States",
            "16th Floor, Odessa, Texas, United States",
            "Suite 82, 44 Shasta Terrace, Las Cruces, United States",
            "Room 1930, 45779 Anhalt Junction, Detroit, Michigan, United States",
            "PO Box 54206, 14 Waubesa Street, Greenville, South Carolina, United States",
            "1st Floor, 78 Barby Park, South Dakota, United States",
            "Room 1426, 7394 Welch Alley, Huntsville, Alabama, United States",
            "20th Floor, 11 Eastwood Road, El Paso, Texas, United States",
            "Suite 92, 9 Hermina Point, Bakersfield, United States",
            string.Empty
        };
        var startDate = new DateTime(2020, 1, 1);
        var range = Math.Max(1, (DateTime.Today - startDate).Days);
        for (var index = 0; index < 20; index++)
        {
            users.Add(new GalleryUser(
                imageIds[random.Next(imageIds.Length)],
                firstNames[random.Next(firstNames.Length)],
                lastNames[random.Next(lastNames.Length)],
                companies[random.Next(companies.Length)],
                addresses[random.Next(addresses.Length)],
                random.Next(21, 63),
                startDate.AddDays(random.Next(range + 1)),
                random.Next(2) == 1));
        }

        return users;
    }
}
