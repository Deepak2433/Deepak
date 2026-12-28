
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.DatabaseTest;
using MauiAppMVVMDEMO.Pages;

using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

#if WINDOWS
using Windows.System;
using Windows.UI.Core;
#endif

namespace MauiAppMVVMDEMO
{
    public partial class App : Application
    {
#if WINDOWS
        private Microsoft.UI.Xaml.FrameworkElement? _windowsRootElement;
#endif

        public App()
        {
            InitializeComponent();

            // =====================================================
            // RESET LOGIN SESSION ON EVERY APP START
            // =====================================================


            System.Diagnostics.Debug.WriteLine(
                "[APP STARTUP] Previous login session cleared.");

            // =====================================================
            // NETWORK MONITORING
            // =====================================================

            NetworkHelper.StartMonitoring();
            NetworkMonitor.Start();

            // =====================================================
            // APPLICATION STARTUP
            // =====================================================

            /*  //#if WINDOWS

            //            DatabaseTestPage? databaseTestPage =
            //                IPlatformApplication.Current?
            //                    .Services
            //                    .GetService<DatabaseTestPage>();

            //            if (databaseTestPage != null)
            //            {
            //                MainPage =
            //                    new NavigationPage(databaseTestPage);
            //            }
            //            else
            //            {
            //                MainPage =
            //                    new NavigationPage(new Splash());
            //            }
            */



            MainPage = new NavigationPage(
                new Splash());



            // =====================================================
            // WINDOWS CTRL + G
            // =====================================================

            /*#if WINDOWS
                        RegisterWindowsKeyboardShortcut();
            #endif
                    }

            #if WINDOWS

                    private void RegisterWindowsKeyboardShortcut()
                    {
                        try
                        {
                            Microsoft.Maui.Controls.Window? mauiWindow =
                                Windows.FirstOrDefault();

                            if (mauiWindow == null)
                            {
                                System.Diagnostics.Debug.WriteLine(
                                    "CTRL + G: MAUI Window not found.");
                                return;
                            }

                            if (mauiWindow.Handler == null)
                            {
                                mauiWindow.HandlerChanged +=
                                    OnMauiWindowHandlerChanged;
                                return;
                            }

                            AttachWindowsKeyboardHandler(mauiWindow);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G REGISTER ERROR");
                            System.Diagnostics.Debug.WriteLine(ex.Message);
                        }
                    }

                    private void OnMauiWindowHandlerChanged(
                        object? sender,
                        EventArgs e)
                    {
                        if (sender is not Microsoft.Maui.Controls.Window mauiWindow)
                            return;

                        mauiWindow.HandlerChanged -=
                            OnMauiWindowHandlerChanged;

                        AttachWindowsKeyboardHandler(mauiWindow);
                    }

                    private void AttachWindowsKeyboardHandler(
                        Microsoft.Maui.Controls.Window mauiWindow)
                    {
                        try
                        {
                            if (mauiWindow.Handler?.PlatformView
                                is not Microsoft.UI.Xaml.Window nativeWindow)
                            {
                                System.Diagnostics.Debug.WriteLine(
                                    "CTRL + G: Native Windows Window not found.");
                                return;
                            }

                            if (nativeWindow.Content
                                is not Microsoft.UI.Xaml.FrameworkElement root)
                            {
                                System.Diagnostics.Debug.WriteLine(
                                    "CTRL + G: Native root element not found.");
                                return;
                            }

                            _windowsRootElement = root;

                            _windowsRootElement.PreviewKeyDown -=
                                OnWindowsPreviewKeyDown;

                            _windowsRootElement.PreviewKeyDown +=
                                OnWindowsPreviewKeyDown;

                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G: Global Windows keyboard handler READY.");
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G ATTACH ERROR");
                            System.Diagnostics.Debug.WriteLine(ex.Message);
                        }
                    }

                    private void OnWindowsPreviewKeyDown(
                        object sender,
                        Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
                    {
                        try
                        {
                            if (e.Key != VirtualKey.G)
                                return;

                            CoreVirtualKeyStates ctrlState =
                                Microsoft.UI.Input.InputKeyboardSource
                                    .GetKeyStateForCurrentThread(
                                        VirtualKey.Control);

                            bool ctrlPressed =
                                ctrlState.HasFlag(CoreVirtualKeyStates.Down);

                            if (!ctrlPressed)
                                return;

                            if (MainPage is not NavigationPage navigationPage)
                                return;

                            if (navigationPage.CurrentPage is not DatabaseTestPage)
                                return;

                            e.Handled = true;

                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G DETECTED - Returning to Splash.");

                            MainThread.BeginInvokeOnMainThread(ReturnToSplash);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G KEY ERROR");
                            System.Diagnostics.Debug.WriteLine(ex.Message);
                        }
                    }

                    private void ReturnToSplash()
                    {
                        try
                        {
                            MainPage = new NavigationPage(new Splash());

                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G: Splash started.");
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                "CTRL + G SPLASH ERROR");
                            System.Diagnostics.Debug.WriteLine(ex.Message);
                        }
                    }

            #endif */
        }
    }
}
