using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Maui.Controls;
using MauiAppMVVMDEMO.Common;

namespace MauiAppMVVMDEMO.Pages
{
    public partial class PauseDeliveriesPage : ContentPage
    {
        // =====================================================
        // CALENDAR CURRENT MONTH
        // =====================================================

        private DateTime currentMonth =
            new DateTime(
                DateTime.Today.Year,
                DateTime.Today.Month,
                1);


        // =====================================================
        // TEMPORARY SELECTED DATES
        // =====================================================

        private readonly HashSet<DateTime> selectedDates =
            new HashSet<DateTime>();
       

        private DateTime? pauseStartDate;

        private DateTime? pauseEndDate;
        private bool isChangeMode = false;



        // =====================================================
        // CONSTRUCTOR
        // =====================================================

        public PauseDeliveriesPage()
        {
            InitializeComponent();

            CalendarSection.IsVisible = false;

            BuildCalendar();
        }


        // =====================================================
        // PAGE APPEARING
        //
        // Important:
        // When user returns to this page after Pause/Resume,
        // refresh the UI state.
        // =====================================================

        protected override async void OnAppearing()
        {
            base.OnAppearing();

            try
            {
                await PauseHelper.TryAutoResumeAsync();

                await PauseHelper.LoadPauseStateAsync();

                LoadPauseState();

                BuildCalendar();
            }
            catch (Exception ex)
            {
                await DisplayAlert(
                    "Pause Deliveries Error",
                    ex.Message,
                    "OK");
            }
        }

        // =====================================================
        // LOAD CURRENT PAUSE STATE
        // =====================================================

        private void LoadPauseState()
        {
            try
            {
                // =================================================
                // RESET TEMPORARY SELECTION
                // =================================================

                selectedDates.Clear();

                pauseStartDate = null;
                pauseEndDate = null;


                // =================================================
                // GET SAVED PAUSED DATES
                // =================================================

                List<DateTime> pausedDates =
                    PauseHelper
                        .GetAllPausedDates()
                        .Select(x => x.Date)
                        .OrderBy(x => x)
                        .ToList();


                // =================================================
                // RESTORE START + END DATE
                // =================================================

                if (pausedDates.Count > 0)
                {
                    pauseStartDate =
                        pausedDates.First();

                    pauseEndDate =
                        pausedDates.Last();

                    selectedDates.UnionWith(
                        pausedDates);
                }


                // =================================================
                // CHECK ACCOUNT PAUSE STATE
                // =================================================

                bool isPaused =
                    PauseHelper.IsDeliveryPaused();


                // =================================================
                // ACTIVE STATE
                // =================================================

                if (!isPaused)
                {
                    PauseActionSection.IsVisible = true;

                    ResumeActionSection.IsVisible = false;

                    CalendarSection.IsVisible = false;

                    return;
                }


                // =================================================
                // PAUSED STATE
                // =================================================

                PauseActionSection.IsVisible = false;

                ResumeActionSection.IsVisible = true;

                CalendarSection.IsVisible = false;


                // =================================================
                // DISPLAY PAUSE RANGE
                // =================================================

                if (pausedDates.Count == 0)
                {
                    ResumePauseDatesLabel.Text =
                        "Your deliveries are currently paused.";

                    return;
                }


                DateTime startDate =
                    pausedDates.First();

                DateTime endDate =
                    pausedDates.Last();


                if (startDate.Date == endDate.Date)
                {
                    ResumePauseDatesLabel.Text =
                        $"Paused on {startDate:dd MMM yyyy}";
                }
                else
                {
                    ResumePauseDatesLabel.Text =
                        $"Paused from {startDate:dd MMM yyyy} " +
                        $"to {endDate:dd MMM yyyy}";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"LoadPauseState Error: {ex}");
            }
        }


       


        // =====================================================
        // OPEN PAUSE CALENDAR
        // =====================================================


        private void AddPauseDates_Clicked(
    object sender,
    EventArgs e)
        {
            // =====================================================
            // ENTER NEW PAUSE MODE
            // =====================================================

            isChangeMode = false;


            // =====================================================
            // START WITH EMPTY SELECTION
            // =====================================================

            selectedDates.Clear();

            pauseStartDate = null;
            pauseEndDate = null;


            // =====================================================
            // OPEN CALENDAR
            // =====================================================

            CalendarSection.IsVisible = true;


            BuildCalendar();
        }

        // =====================================================
        // CLOSE CALENDAR
        // =====================================================

        private void CloseCalendar_Tapped(
            object sender,
            TappedEventArgs e)
        {
            CalendarSection.IsVisible = false;
        }

        // =====================================================
        // BUILD CALENDAR
        // =====================================================

        private void BuildCalendar()
        {
            CalendarGrid.Children.Clear();

            MonthYearLabel.Text =
                currentMonth.ToString("MMMM yyyy");


            DateTime firstDay =
                new DateTime(
                    currentMonth.Year,
                    currentMonth.Month,
                    1);


            int daysInMonth =
                DateTime.DaysInMonth(
                    currentMonth.Year,
                    currentMonth.Month);


            int startingColumn =
                (int)firstDay.DayOfWeek;


            for (int day = 1;
                 day <= daysInMonth;
                 day++)
            {
                DateTime date =
                    new DateTime(
                        currentMonth.Year,
                        currentMonth.Month,
                        day);


                int index =
                    startingColumn + day - 1;


                int row =
                    index / 7;


                int column =
                    index % 7;


                Button dateButton =
                    CreateDateButton(date);


                CalendarGrid.Add(
                    dateButton,
                    column,
                    row);
            }


            UpdateSelectedDatesLabel();
        }


        // =====================================================
        // CHANGE PAUSE DATES
        // =====================================================

        private void Changes_Clicked(
            object sender,
            EventArgs e)
        {
            try
            {
                // =================================================
                // ENTER CHANGE MODE
                // =================================================

                isChangeMode = true;


                // =================================================
                // GET CURRENT PAUSED DATES
                // =================================================

                List<DateTime> pausedDates =
                    PauseHelper
                        .GetAllPausedDates()
                        .Select(x => x.Date)
                        .OrderBy(x => x)
                        .ToList();


                // =================================================
                // LOAD EXISTING RANGE INTO TEMPORARY SELECTION
                // =================================================

                selectedDates.Clear();

                pauseStartDate = null;
                pauseEndDate = null;


                if (pausedDates.Count > 0)
                {
                    pauseStartDate =
                        pausedDates.First();

                    pauseEndDate =
                        pausedDates.Last();

                    selectedDates.UnionWith(
                        pausedDates);
                }


                // =================================================
                // OPEN CALENDAR
                // =================================================

                CalendarSection.IsVisible = true;


                // =================================================
                // SHOW MONTH OF CURRENT START DATE
                // =================================================

                if (pauseStartDate.HasValue)
                {
                    currentMonth =
                        new DateTime(
                            pauseStartDate.Value.Year,
                            pauseStartDate.Value.Month,
                            1);
                }


                // =================================================
                // BUILD CALENDAR
                // =================================================

                BuildCalendar();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Changes_Clicked Error: {ex}");
            }
        }

        private Button CreateDateButton(
     DateTime date)
        {
            // =====================================================
            // NORMALIZE DATE
            // =====================================================

            date = date.Date;


            // =====================================================
            // MINIMUM PAUSE DATE
            // =====================================================

            DateTime minimumPauseDate =
                PauseHelper
                    .GetMinimumPauseDate()
                    .Date;


            // =====================================================
            // CHECK SELECTION STATE
            // =====================================================

            bool isSelected =
                selectedDates.Contains(date);


            bool isStartDate =
                pauseStartDate.HasValue &&
                pauseStartDate.Value.Date == date;


            bool isEndDate =
                pauseEndDate.HasValue &&
                pauseEndDate.Value.Date == date;


            bool canSelect =
                date >= minimumPauseDate;


            // =====================================================
            // DEFAULT BUTTON
            // =====================================================

            Button button =
                new Button
                {
                    Text = date.Day.ToString(),

                    HeightRequest = 40,

                    WidthRequest = 40,

                    Padding = 0,

                    CornerRadius = 20,

                    FontSize = 14,

                    IsEnabled = canSelect
                };


            // =====================================================
            // SELECTED DATE
            // =====================================================

            if (isSelected)
            {
                button.BackgroundColor =
                    Colors.Black;

                button.TextColor =
                    Colors.White;
            }
            else
            {
                button.BackgroundColor =
                    Colors.Transparent;

                button.TextColor =
                    Colors.Black;
            }


            // =====================================================
            // START / END DATE
            //
            // Keep them selected as part of the range.
            // =====================================================

            if (isStartDate || isEndDate)
            {
                button.BackgroundColor =
                    Colors.Black;

                button.TextColor =
                    Colors.White;
            }


            // =====================================================
            // CLICK
            // =====================================================

            button.Clicked +=
                (sender, args) =>
                {
                    ToggleDate(date);
                };


            return button;
        }




        // =====================================================
        // SELECT START DATE → END DATE
        // =====================================================

        private void ToggleDate(
            DateTime date)
        {
            date = date.Date;


            // =====================================================
            // MINIMUM ALLOWED DATE
            // =====================================================

            DateTime minimumPauseDate =
                PauseHelper
                    .GetMinimumPauseDate()
                    .Date;


            // =====================================================
            // DON'T ALLOW DATE BEFORE BUSINESS MINIMUM
            // =====================================================

            if (date < minimumPauseDate)
            {
                return;
            }


            // =====================================================
            // CASE 1:
            // NO START DATE YET
            // =====================================================

            if (!pauseStartDate.HasValue)
            {
                pauseStartDate = date;

                pauseEndDate = null;

                selectedDates.Clear();

                selectedDates.Add(date);

                BuildCalendar();

                return;
            }


            // =====================================================
            // CASE 2:
            // START EXISTS BUT END DOES NOT
            // =====================================================

            if (!pauseEndDate.HasValue)
            {
                // -------------------------------------------------
                // USER SELECTED SAME DATE AGAIN
                // -------------------------------------------------

                if (date == pauseStartDate.Value.Date)
                {
                    // Keep start selected.
                    BuildCalendar();

                    return;
                }


                // -------------------------------------------------
                // USER SELECTED END DATE
                // -------------------------------------------------

                DateTime start =
                    pauseStartDate.Value.Date;

                DateTime end =
                    date.Date;


                // -------------------------------------------------
                // REVERSE SELECTION
                //
                // Example:
                // first = 25
                // second = 18
                //
                // Automatically convert to:
                // Start = 18
                // End   = 25
                // -------------------------------------------------

                if (end < start)
                {
                    DateTime temporary =
                        start;

                    start =
                        end;

                    end =
                        temporary;
                }


                pauseStartDate =
                    start;

                pauseEndDate =
                    end;


                // -------------------------------------------------
                // AUTOMATICALLY SELECT ENTIRE RANGE
                // -------------------------------------------------

                selectedDates.Clear();

                for (
                    DateTime selectedDate = start;
                    selectedDate <= end;
                    selectedDate = selectedDate.AddDays(1))
                {
                    selectedDates.Add(
                        selectedDate);
                }


                BuildCalendar();

                return;
            }


            // =====================================================
            // CASE 3:
            // BOTH START + END ALREADY EXIST
            //
            // A NEW TAP starts a NEW range.
            // =====================================================

            pauseStartDate = date;

            pauseEndDate = null;

            selectedDates.Clear();

            selectedDates.Add(date);

            BuildCalendar();
        }



        // =====================================================
        // PREVIOUS MONTH
        // =====================================================

        private void PreviousMonth_Clicked(
            object sender,
            EventArgs e)
        {
            DateTime minimumMonth =
                new DateTime(
                    DateTime.Today.Year,
                    DateTime.Today.Month,
                    1);


            DateTime previousMonth =
                currentMonth.AddMonths(-1);


            if (previousMonth < minimumMonth)
            {
                return;
            }


            currentMonth =
                previousMonth;


            BuildCalendar();
        }


        // =====================================================
        // NEXT MONTH
        // =====================================================

        private void NextMonth_Clicked(
            object sender,
            EventArgs e)
        {
            currentMonth =
                currentMonth.AddMonths(1);

            BuildCalendar();
        }


        // =====================================================
        // CLEAR ALL
        // =====================================================

        private void ClearAll_Clicked(
            object sender,
            EventArgs e)
        {
            selectedDates.Clear();

            pauseStartDate = null;

            pauseEndDate = null;


          

            BuildCalendar();

            UpdateSelectedDatesLabel();


        }

        // =====================================================
        // CONFIRM PAUSE / CHANGE PAUSE
        // =====================================================

        private async void Confirm_Clicked(
            object sender,
            EventArgs e)
        {
            // =====================================================
            // BOTH DATES REQUIRED
            // =====================================================

            if (!pauseStartDate.HasValue ||
                !pauseEndDate.HasValue)
            {
                await DisplayAlert(
                    "Pause Deliveries",
                    "Please select a start date and an end date.",
                    "OK");

                return;
            }


            // =====================================================
            // SAFETY CHECK
            // =====================================================

            if (pauseStartDate.Value.Date >
                pauseEndDate.Value.Date)
            {
                await DisplayAlert(
                    "Pause Deliveries",
                    "Start date cannot be after end date.",
                    "OK");

                return;
            }


            // =====================================================
            // REBUILD COMPLETE RANGE
            // =====================================================

            selectedDates.Clear();


            DateTime date =
                pauseStartDate.Value.Date;


            while (date <= pauseEndDate.Value.Date)
            {
                selectedDates.Add(date);

                date =
                    date.AddDays(1);
            }

            try
{
    if (isChangeMode)
    {
        await PauseHelper.ReplacePausedDatesAsync(
            selectedDates);
    }
    else
    {
        await PauseHelper.PauseDatesAsync(
            selectedDates);
    }

    await DisplayAlert(
        "Success",
        isChangeMode
            ? "Pause dates updated successfully."
            : "Deliveries paused successfully.",
        "OK");

    CalendarSection.IsVisible = false;

    await PauseHelper.LoadPauseStateAsync();

    LoadPauseState();

    BuildCalendar();
}
catch (Exception ex)
{
    await DisplayAlert(
        "Pause Deliveries Error",
        ex.Message,
        "OK");
}
 

          


            // =====================================================
            // SUCCESS MESSAGE
            // =====================================================

            string message;


            if (pauseStartDate.Value.Date ==
                pauseEndDate.Value.Date)
            {
                message =
                    $"Delivery paused on " +
                    $"{pauseStartDate.Value:dd MMM yyyy}.";
            }
            else
            {
                message =
                    $"Deliveries paused from " +
                    $"{pauseStartDate.Value:dd MMM yyyy} " +
                    $"to " +
                    $"{pauseEndDate.Value:dd MMM yyyy}.";
            }


            await DisplayAlert(
                isChangeMode
                    ? "Pause Dates Updated"
                    : "Pause Deliveries",
                message,
                "OK");


            // =====================================================
            // EXIT CHANGE MODE
            // =====================================================

            isChangeMode = false;


            // =====================================================
            // CLOSE CALENDAR
            // =====================================================

            CalendarSection.IsVisible =
                false;


            // =====================================================
            // RELOAD SAVED STATE
            // =====================================================

            LoadPauseState();

            BuildCalendar();
        }



        // =====================================================
        // RESUME DELIVERIES
        // =====================================================

        private async void ResumeDeliveries_Clicked(
            object sender,
            EventArgs e)
        {
            bool confirm =
                await DisplayAlert(
                    "Resume Deliveries",
                    "Do you want to resume all " +
                    "your deliveries now?",
                    "Resume",
                    "Cancel");


            if (!confirm)
            {
                return;
            }


            // =================================================
            // RESUME ENTIRE ACCOUNT
            // =================================================

            await DeliveryHelper.ResumeAllDeliveriesAsync();


            // =================================================
            // GET NEXT VALID DELIVERY DATE
            // =================================================

            DateTime nextDeliveryDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate();


            // =================================================
            // SUCCESS
            // =================================================

            await DisplayAlert(
                "Deliveries Resumed",
                $"Your deliveries have been resumed.\n\n" +
                $"Next eligible delivery:\n" +
                $"{nextDeliveryDate:dd MMM yyyy}",
                "OK");


            // =================================================
            // REFRESH PAGE
            // =================================================

            selectedDates.Clear();

            CalendarSection.IsVisible =
                false;


            LoadPauseState();

            BuildCalendar();
        }


        // =====================================================
        // UPDATE SELECTED DATE COUNT
        // =====================================================

        private void UpdateSelectedDatesLabel()
        {
            if (pauseStartDate.HasValue &&
                pauseEndDate.HasValue)
            {
                int count =
                    selectedDates.Count;

                SelectedDatesLabel.Text =
                    $"{pauseStartDate.Value:dd MMM} - " +
                    $"{pauseEndDate.Value:dd MMM} " +
                    $"({count} dates)";

                return;
            }


            if (pauseStartDate.HasValue)
            {
                SelectedDatesLabel.Text =
                    $"Start date: " +
                    $"{pauseStartDate.Value:dd MMM yyyy}" +
                    "\nSelect an end date";

                return;
            }


            SelectedDatesLabel.Text =
                "Select a start date";
        }
    }
}