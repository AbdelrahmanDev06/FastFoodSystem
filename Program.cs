namespace FastFoodPOS;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        if (!Db.Initialize()) return;

        while (true)
        {
            LoginForm login = new LoginForm();
            if (login.ShowDialog() != DialogResult.OK) break;

            if (Session.IsChef)
            {
                Application.Run(new KitchenServer.KitchenForm());
                break;
            }

            MainForm main = new MainForm();
            Application.Run(main);
            if (!main.LoggedOut) break;
        }
    }
}
