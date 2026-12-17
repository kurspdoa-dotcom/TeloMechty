using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;


namespace FitnessClub.Client;

public partial class MainWindow : Window
{
    private readonly ClubDatabase database = ClubDatabase.ForApplication(
        Environment.GetEnvironmentVariable("ConnectionStrings__Club"));
    private readonly ClubService club;
    private Session? session;
    private Card? card;
    private List<ClientRow> clients = [];
    private bool descending;
    private bool busy;

    public MainWindow()
    {
        club = new ClubService(database);
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("ru-RU");
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        ReportFrom.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        ReportTo.SelectedDate = DateTime.Today;
        SizeChanged += (_, _) => UpdateLayoutForSize();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        UpdateLayoutForSize();
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("--setup"))
        {
            LoginButton.IsEnabled = false;
            try
            {
                Root.IsEnabled = false;
                await database.InitializeAsync();
                bool needsAdmin = !await ClubService.HasAdministrator(database);
                Root.IsEnabled = true;
                if (needsAdmin)
                {
                    var form = new EntryDialog(this, "Первый администратор", "Создать");
                    var email = form.TextField("Email", "Электронная почта");
                    var password = form.PasswordField();
                    if (!form.Run(() => ClubService.CreateAdministrator(database, email.Text, password.Password)))
                    {
                        Close();
                        return;
                    }
                    LoginEmail.Text = email.Text;
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, ClubService.Message(error), "Настройка БД");
                Close();
                return;
            }
            finally { Root.IsEnabled = LoginButton.IsEnabled = true; }
        }
        LoginEmail.Focus();
    }

    private void UpdateLayoutForSize()
    {
        bool compact = ActualWidth < 900;
        bool narrow = ActualWidth < 620;
        DockPanel.SetDock(Sidebar, compact ? Dock.Top : Dock.Left);
        Sidebar.Width = compact ? double.NaN : 180;
        NavLayout.Margin = compact ? new Thickness(8, 4, 8, 4) : new Thickness(14, 24, 14, 15);
        Brand.Margin = compact ? new Thickness(2) : new Thickness(2, 0, 0, 36);
        BrandName.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        NavRule.Visibility = RoleLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        NavItems.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
        Grid.SetColumn(NavItems, compact ? 1 : 0);
        Grid.SetColumn(AccountNav, compact ? 2 : 0);
        Grid.SetRow(NavItems, compact ? 0 : 1);
        Grid.SetRow(AccountNav, compact ? 0 : 2);
        Workspace.Margin = compact ? new Thickness(10, 8, 10, 8) : new Thickness(24, 18, 24, 18);
        GuestArtColumn.Width = new GridLength(ActualWidth < 740 ? 0 : 47, GridUnitType.Star);
        GuestArt.Visibility = ActualWidth < 740 ? Visibility.Collapsed : Visibility.Visible;
        CardActions.MaxWidth = narrow ? Math.Max(280, ActualWidth - 60) : double.PositiveInfinity;
        Grid.SetColumnSpan(SearchPanel, narrow ? 3 : 1);
        Grid.SetColumn(FilterPanel, narrow ? 0 : 1);
        Grid.SetRow(FilterPanel, narrow ? 1 : 0);
        Grid.SetRow(ResetFilter, narrow ? 1 : 0);
        SearchPanel.Margin = narrow ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 12, 0);
    }

    private bool IsAdmin => session?.Role == "admin";

    private void ShowPage(FrameworkElement page)
    {
        foreach (var element in new FrameworkElement[] { GuestPage, ListPage, CardPage, ReportPage })
            element.Visibility = element == page ? Visibility.Visible : Visibility.Collapsed;
        Sidebar.Visibility = session != null ? Visibility.Visible : Visibility.Collapsed;
        LogoutButton.Visibility = session == null ? Visibility.Collapsed : Visibility.Visible;
        RoleLabel.Text = session == null ? "Гость" : IsAdmin ? "Администратор" : "Клиент";
        NavClients.Visibility = NavReport.Visibility = IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        NavClients.Tag = page == ReportPage ? null : "active";
        NavReport.Tag = page == ReportPage ? "active" : null;
        LoginButton.IsDefault = session == null;
        Notice.Text = "";
    }

    private void ShowGuest()
    {
        session = null;
        clients.Clear();
        card = null;
        LoginPassword.Clear();
        PasswordError.Text = EmailError.Text = "";
        ShowPage(GuestPage);
    }

    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Root.IsEnabled = false;
        Notice.Text = "";
        try { await action(); }
        catch (InputError e) when (GuestPage.IsVisible && e.Field == "Email") { EmailError.Text = e.Message; }
        catch (InputError e) when (GuestPage.IsVisible && e.Field == "Password") { PasswordError.Text = e.Message; }
        catch (Exception e) { Notice.Text = ClubService.Message(e); }
        finally { Root.IsEnabled = true; busy = false; }
    }

    private async void Login_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        PasswordError.Text = EmailError.Text = "";
        session = await club.SignIn(new Login(LoginEmail.Text, LoginPassword.Password));
        LoginPassword.Clear();
        if (IsAdmin) await LoadClients(); else await OpenCard(session.ClientId!.Value);
    });

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        club.SignOut();
        ShowGuest();
    }

    private void Register_Click(object sender, RoutedEventArgs e)
    {
        bool returning = sender == ReturningClient;
        var form = new EntryDialog(this, returning ? "Доступ к моей карточке" : "Регистрация нового клиента", "Зарегистрироваться");
        var linkCode = returning ? form.TextField("LinkCode", "Одноразовый код от администратора", null, 6) : null;
        form.ProfileFields();
        var password = form.PasswordField();
        if (form.Run(() =>
        {
            string? code = linkCode?.Text.Trim();
            if (returning && (code?.Length != 6 || !code.All(char.IsAsciiDigit)))
                throw new InputError("LinkCode", "Введите шестизначный код из вашей карточки.");
            return club.Register(new Registration(form.ReadProfile(), password.Password, code));
        }))
        {
            LoginEmail.Text = form.ReadProfile().Email;
            Notice.Text = "Учетная запись создана. Введите пароль для входа.";
            LoginPassword.Focus();
        }
    }

    private async Task LoadClients()
    {
        clients = await club.ListClients();
        ApplyFilter();
        ShowPage(ListPage);
    }

    private async void Clients_Click(object sender, RoutedEventArgs e) => await Run(LoadClients);
    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        ActiveFilter.SelectedIndex = 0;
        descending = false;
        ApplyFilter();
    }

    private void Sort_Click(object sender, RoutedEventArgs e)
    {
        descending = !descending;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (ClientList == null || ListEmpty == null) return;
        string text = Search.Text.Trim();
        bool phoneQuery = text.Length > 0 && text.All(c => char.IsDigit(c) || "+-() ".Contains(c));
        string digits = string.Concat(text.Where(char.IsDigit));
        var rows = clients.Where(c => c.FullName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            || (c.Email?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
            || (phoneQuery && digits.Length > 0 && string.Concat(c.Phone.Where(char.IsDigit)).Contains(digits)));
        if (ActiveFilter.SelectedIndex == 1) rows = rows.Where(c => c.Status == "Действует");
        if (ActiveFilter.SelectedIndex == 2) rows = rows.Where(c => c.Status != "Действует");
        var order = descending ? rows.OrderByDescending(c => c.LastName) : rows.OrderBy(c => c.LastName);
        SortButton.Content = descending ? "ФИО ↓" : "ФИО ↑";
        var visibleClients = order.ThenBy(c => c.FirstName).ThenBy(c => c.Id).ToList();
        ClientList.ItemsSource = visibleClients;
        RowCount.Text = $"Показано клиентов: {visibleClients.Count} из {clients.Count}";
        ListEmpty.Text = clients.Count == 0 ? "Карточек клиентов пока нет" : "По вашему запросу клиентов нет";
        ListEmpty.Visibility = visibleClients.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).DataContext is ClientRow client) await Run(() => OpenCard(client.Id));
    }

    private async void List_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(ClientList, source) is DataGridRow { Item: ClientRow row })
            await Run(() => OpenCard(row.Id));
    }

    private async Task OpenCard(int id)
    {
        card = await club.Read(id);
        var c = card.Client;
        CardName.Text = c.FullName;
        ProfileInitials.Text = InitialsConverter.FirstLetter(c.LastName) + InitialsConverter.FirstLetter(c.FirstName);
        NoVisits.Visibility = card.Visits.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoMemberships.Visibility = card.Memberships.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Contacts.Text = string.Join("   |   ", new[] { c.Phone, c.Email, c.BirthDate?.ToString("dd.MM.yyyy") }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        AccountState.Text = c.HasAccount ? "Есть учетная запись" : "Учетная запись отсутствует";
        MembershipStatus.Text = $"Абонемент: {c.Status.ToLowerInvariant()}";
        Visits.ItemsSource = card.Visits;
        Memberships.ItemsSource = card.Memberships;
        CardActions.Visibility = BackButton.Visibility = EditButtons.Visibility = IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        LinkCodeButton.Visibility = IsAdmin && !c.HasAccount ? Visibility.Visible : Visibility.Collapsed;
        ShowPage(CardPage);
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var form = new EntryDialog(this, "Новая карточка", "Создать");
        form.ProfileFields();
        int id = 0;
        if (form.Run(async () => id = (await club.Create(form.ReadProfile())).Id))
        {
            History.SelectedIndex = 0;
            await Run(() => OpenCard(id));
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        var client = card!.Client;
        var form = new EntryDialog(this, "Изменение карточки", "Сохранить");
        form.ProfileFields(client);
        if (form.Run(() => club.Update(client.Id, form.ReadProfile())))
            await Run(() => OpenCard(client.Id));
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var client = card!.Client;
        if (MessageBox.Show(this, $"Удалить карточку «{client.FullName}»?", "Удаление карточки",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await Run(async () =>
            {
                await club.Delete(client.Id);
                await LoadClients();
            });
    }

    private async void Membership_Click(object sender, RoutedEventArgs e)
    {
        int id = card!.Client.Id;
        var form = new EntryDialog(this, "Оформление абонемента", "Оформить");
        var start = form.DateField("StartDate", "Дата начала", DateTime.Today);
        var end = form.DateField("EndDate", "Дата окончания включительно", DateTime.Today.AddMonths(1).AddDays(-1));
        var price = form.TextField("Price", "Стоимость, руб.");
        if (form.Run(() => club.AddMembership(id,
            new MembershipInput(EntryDialog.Date(start, "StartDate"), EntryDialog.Date(end, "EndDate"), EntryDialog.Money(price, "Price")))))
        {
            History.SelectedIndex = 1;
            await Run(() => OpenCard(id));
        }
    }

    private async void LinkCode_Click(object sender, RoutedEventArgs e)
    {
        if (card == null) return;
        await Run(async () =>
        {
            var result = await club.GenerateLinkCode(card.Client.Id);
            MessageBox.Show(this,
                $"Код привязки: {result.Code}\nДействует до: {result.ExpiresAt:dd.MM.yyyy HH:mm}\n\nСообщите этот код клиенту для привязки учетной записи при регистрации.",
                "Код привязки", MessageBoxButton.OK, MessageBoxImage.Information);
        });
    }

    private async void Visit_Click(object sender, RoutedEventArgs e)
    {
        var current = card!;
        var form = new EntryDialog(this, "Регистрация посещения", "Записать визит");
        var date = form.DateField("VisitedAt", "Дата визита", DateTime.Today);
        var price = form.TextField("SinglePrice", "Стоимость разового визита, руб.");
        bool Covered(DateTime? day) => current.Memberships.Any(s => day >= s.StartDate && day <= s.EndDate);

        void UpdateMode()
        {
            bool covered = Covered(date.SelectedDate);
            if (covered) price.Text = "Включено в абонемент";
            else if (!price.IsEnabled) price.Clear();
            price.IsEnabled = !covered;
            price.ToolTip = covered ? "На эту дату действует абонемент" : null;
        }
        UpdateMode();
        date.SelectedDateChanged += (_, _) => UpdateMode();
        if (form.Run(() =>
        {
            var when = EntryDialog.Date(date, "VisitedAt").Add(DateTime.Now.TimeOfDay);
            decimal? amount = Covered(when.Date) ? null : EntryDialog.Money(price, "SinglePrice");
            return club.RecordVisit(current.Client.Id, new VisitInput(when, amount));
        }))
        {
            History.SelectedIndex = 0;
            await Run(() => OpenCard(current.Client.Id));
        }
    }

    private async void Report_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(ReportPage);
        await Run(ShowReport);
    }

    private async void RunReport_Click(object sender, RoutedEventArgs e) => await Run(ShowReport);

    private async Task ShowReport()
    {
        PeriodError.Text = "";
        RenderReport(null);
        var start = ReportFrom.SelectedDate;
        var end = ReportTo.SelectedDate;
        if (start == null || end == null || end < start)
        {
            PeriodError.Text = "Выберите корректный период.";
            return;
        }
        var report = await club.Report(
            DateOnly.FromDateTime(start.Value), DateOnly.FromDateTime(end.Value));
        RenderReport(report);
    }
}
