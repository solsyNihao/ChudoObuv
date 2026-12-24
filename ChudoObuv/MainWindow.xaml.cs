using ChudoObuv.Models;
using ChudoObuv.Services;
using Npgsql;
using System.Diagnostics;
using System.Windows;
using static ChudoObuv.Services.Database;

namespace ChudoObuv;

public partial class MainWindow : Window
{
    private Customer? user;
    private List<Product> all = new();
    public MainWindow()
    {
        InitializeComponent();
        DbPassword.Focus();
    }

    private async void LoadClick(object sender, RoutedEventArgs e)
    {
        IsEnabled = false;
        StatusText.Text = "Загрузка…";
        Catalog.ItemsSource = null;
        try
        {


            var date = DateOnly.FromDateTime(DateTime.Today);
            all = await Database.LoadAsync(DbPassword.Password, date);
            var category = Category.SelectedItem ?? "";
            Category.ItemsSource = all.Select(p => p.Category).Distinct().Order().Prepend("Все категории");
            Category.SelectedIndex = Math.Max(0, Category.Items.IndexOf(category));
            if (Sort.SelectedIndex < 0) Sort.SelectedIndex = 0;
            Filter(sender, e);
            DbLabel.Visibility = DbPassword.Visibility = LoadButton.Visibility = Visibility.Collapsed;
            Session.Visibility = Person.Visibility = Visibility.Visible;
        }
        catch (PostgresException error)
        {
            StatusText.Text = $"PostgreSQL {error.SqlState}: {error.MessageText}";
        }
        catch (NpgsqlException)
        {
            StatusText.Text = "Проверьте сервер, порт и параметры подключения.";
        }
        catch (Exception error)
        {
            StatusText.Text = $"Не удалось открыть каталог: {error.Message}";
        }
        finally
        {
            IsEnabled = true;
        }
    }
    private static void Error(string text) =>
    MessageBox.Show(text, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);

    private async void SignIn(object sender, RoutedEventArgs e)
    {
        if (user == null)
        {
            string login = Login.Text.Trim();
            if (login == "") { Error("Введите логин."); return; }
            IsEnabled = false;
            try { user = await Database.LoginAsync(DbPassword.Password, login); }
            catch (Exception) { Error("Не удалось войти. Проверьте подключение к БД."); return; }
            finally { IsEnabled = true; }
            if (user == null) { Error("Логин не найден. Проверьте написание."); return; }
        }
        else
        {
            user = null;
            Login.Clear();
            Query.Clear();
            Category.SelectedIndex = Sort.SelectedIndex = 0;
        }
        Login.IsEnabled = user == null;
        EnterButton.Content = user == null ? "Войти" : "Выйти";
        Person.Text = user == null ? "Гость" : $"{user.Name}\n{user.Role}";
        Filter(sender, e);
    }

    private void Category_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {

    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        Tools.Visibility = user == null ? Visibility.Collapsed : Visibility.Visible;
        var products = all;
        if (user != null)
        {
            var q = Query.Text.Trim();
            products = all.Where(p => Category.SelectedIndex <= 0 || p.Category == (string)Category.SelectedItem)
                .Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || p.Description.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => Sort.SelectedIndex == 1 ? -p.FinalPrice : p.FinalPrice).ToList();
        }
        var date = DateOnly.FromDateTime(DateTime.Today);
        Catalog.ItemsSource = products.Select(product => new
        {
            Item = product,
            Photo = ProductImage.Load(product.ImageName)
        }).ToList();

        var pairs = products.Sum(product => product.Pairs);
        var discounts = products.Count(product => product.HasDiscount);
        StatusText.Text = $"На {date:dd.MM.yyyy}  ·  Моделей: {products.Count} из {all.Count}  ·  Пар: {pairs}  ·  Со скидкой: {discounts}";
        if (products.Count == 0) StatusText.Text = "Нет моделей. Очистите поиск или смените категорию.";
    }


}