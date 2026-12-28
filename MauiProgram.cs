using CommunityToolkit.Maui;
using FreshFarm.Database;
using FreshFarm.Database.Connection;
using FreshFarm.Database.Services;
using ZXing.Net.Maui.Controls;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.LifecycleEvents;
using MauiAppMVVMDEMO.Pages;
using FreshFarm.Database.Services;
 



#if WINDOWS
using Windows.System;
using Windows.UI.Core;
#endif

namespace MauiAppMVVMDEMO;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder =
            MauiApp.CreateBuilder();

    //    builder.Services.AddSingleton<DatabaseConnection>(
    //_ => new DatabaseConnection(
    //    Conn_Session._conn_Str));


        // =========================================================
        // DATABASE SERVICE
        // =========================================================

        builder.Services.AddSingleton<DatabaseService>();

        // Customer profile database integration
        builder.Services.AddSingleton<CustomerProfileService>();

        builder.Services.AddTransient<LoginPage>();

        builder.Services.AddTransient<ProductDynamicPage>();
      

        // =========================================================
        // DATABASE TEST PAGE
        // =========================================================

        //builder.Services.AddTransient<DatabaseTestPage>();

        // =========================================================
        // MAUI APPLICATION
        // =========================================================

        builder
            .UseMauiApp<App>()
            .UseBarcodeReader()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont(
                    "OpenSans-Regular.ttf",
                    "OpenSansRegular");

                fonts.AddFont(
                    "OpenSans-Semibold.ttf",
                    "OpenSansSemibold");
            });

        // =========================================================
        // ANDROID ENTRY CUSTOMIZATION
        // =========================================================

#if ANDROID

        EntryHandler.Mapper.AppendToMapping(
            "RemoveUnderline",
            (handler, view) =>
            {
                handler.PlatformView.Background = null;
            });

#endif

        // =========================================================
        // WINDOWS LIFECYCLE
        // =========================================================

#if WINDOWS

        builder.ConfigureLifecycleEvents(
            lifecycle =>
            {
                lifecycle.AddWindows(
                    windows =>
                    {
                        windows.OnWindowCreated(
                            nativeWindow =>
                            {
                                RegisterCtrlG(
                                    nativeWindow);
                            });
                    });
            });

#endif

        return builder.Build();
    }

#if WINDOWS

    // =============================================================
    // REGISTER CTRL + G
    // =============================================================

    private static void RegisterCtrlG(
        Microsoft.UI.Xaml.Window nativeWindow)
    {
        try
        {
            System.Diagnostics.Debug.WriteLine(
                "==========================================");

            System.Diagnostics.Debug.WriteLine(
                "WINDOW CREATED");

            System.Diagnostics.Debug.WriteLine(
                "Registering CTRL + G...");

            System.Diagnostics.Debug.WriteLine(
                "==========================================");

            // -----------------------------------------------------
            // GET NATIVE ROOT CONTENT
            // -----------------------------------------------------

            if (nativeWindow.Content
                is not Microsoft.UI.Xaml.FrameworkElement root)
            {
                System.Diagnostics.Debug.WriteLine(
                    "CTRL + G ERROR: Native root not found.");

                return;
            }

            // -----------------------------------------------------
            // REMOVE FIRST
            // Prevent duplicate registration
            // -----------------------------------------------------

            root.PreviewKeyDown -=
                OnWindowsPreviewKeyDown;

            // -----------------------------------------------------
            // REGISTER
            // -----------------------------------------------------

            root.PreviewKeyDown +=
                OnWindowsPreviewKeyDown;

            System.Diagnostics.Debug.WriteLine(
                "CTRL + G REGISTERED SUCCESSFULLY.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                "CTRL + G REGISTRATION ERROR");

            System.Diagnostics.Debug.WriteLine(
                ex.ToString());
        }
    }

    // =============================================================
    // WINDOWS PREVIEW KEY DOWN
    // =============================================================

    private static void OnWindowsPreviewKeyDown(
        object sender,
        Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        try
        {
            // -----------------------------------------------------
            // CHECK G
            // -----------------------------------------------------

            if (e.Key != VirtualKey.G)
            {
                return;
            }

            // -----------------------------------------------------
            // CHECK CTRL
            // -----------------------------------------------------

            CoreVirtualKeyStates ctrlState =
                Microsoft.UI.Input.InputKeyboardSource
                    .GetKeyStateForCurrentThread(
                        VirtualKey.Control);

            bool ctrlPressed =
                ctrlState.HasFlag(
                    CoreVirtualKeyStates.Down);

            if (!ctrlPressed)
            {
                return;
            }

            // -----------------------------------------------------
            // GET CURRENT MAUI APPLICATION
            // -----------------------------------------------------

            Microsoft.Maui.Controls.Application?
                application =
                    Microsoft.Maui.Controls.Application.Current;

            if (application == null)
            {
                System.Diagnostics.Debug.WriteLine(
                    "CTRL + G: Application not found.");

                return;
            }

            // -----------------------------------------------------
            // CHECK CURRENT PAGE
            // -----------------------------------------------------

            if (application.MainPage
                is not NavigationPage navigationPage)
            {
                System.Diagnostics.Debug.WriteLine(
                    "CTRL + G: MainPage is not NavigationPage.");

                return;
            }

            //if (navigationPage.CurrentPage
            //    is not DatabaseTestPage)
            //{
            //    System.Diagnostics.Debug.WriteLine(
            //        "CTRL + G: DatabaseTestPage is not active.");

            //    return;
            //}

            // -----------------------------------------------------
            // CTRL + G DETECTED
            // -----------------------------------------------------

            e.Handled = true;

            System.Diagnostics.Debug.WriteLine(
                "==========================================");

            System.Diagnostics.Debug.WriteLine(
                "CTRL + G DETECTED");

            System.Diagnostics.Debug.WriteLine(
                "DatabaseTestPage is active.");

            System.Diagnostics.Debug.WriteLine(
                "Opening Splash...");

            System.Diagnostics.Debug.WriteLine(
                "==========================================");

            MainThread.BeginInvokeOnMainThread(
                () =>
                {
                    application.MainPage =
                        new NavigationPage(
                            new Splash());
                });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                "CTRL + G ERROR");

            System.Diagnostics.Debug.WriteLine(
                ex.ToString());
        }
    }

#endif
}