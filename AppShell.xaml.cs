using MauiAppMVVMDEMO.Pages.AccountPages;
namespace MauiAppMVVMDEMO
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(
    nameof(ChangePasswordPage),
    typeof(ChangePasswordPage));
        }
    }
}
