@IsTest
private class CoverageHolidayRecurrenceTest {
    // Recurring holidays expand RecursYearly, RecursWeekly, and RecursMonthlyNth
    // (and the other documented RecurrenceType values) into the dates
    // BusinessHours closes. Dates outside RecurrenceStartDate through
    // RecurrenceEndDateOnly stay open. Partial-day windows still apply on
    // each occurrence. 24-hour business hours stay open on recurring holidays.

    @IsTest
    static void yearlyWeeklyAndNthRecurrencesCloseMatchingDates() {
        BusinessHours weekday = weekdayHours('Recurrence expansion weekday');
        insert weekday;

        insert new Holiday(
            Name = 'Yearly shutdown',
            ActivityDate = Date.newInstance(2026, 1, 7),
            IsAllDay = true,
            IsRecurrence = true,
            RecurrenceType = 'RecursYearly',
            RecurrenceInterval = 1,
            RecurrenceStartDate = Date.newInstance(2026, 1, 7),
            RecurrenceEndDateOnly = Date.newInstance(2027, 1, 7),
            RecurrenceDayOfMonth = 7,
            RecurrenceMonthOfYear = 'January'
        );
        insert new Holiday(
            Name = 'Biweekly Wednesday',
            ActivityDate = Date.newInstance(2026, 1, 7),
            IsAllDay = true,
            IsRecurrence = true,
            RecurrenceType = 'RecursWeekly',
            RecurrenceInterval = 2,
            RecurrenceStartDate = Date.newInstance(2026, 1, 7),
            RecurrenceEndDateOnly = Date.newInstance(2026, 2, 4),
            RecurrenceDayOfWeekMask = 8
        );
        insert new Holiday(
            Name = 'First Monday morning',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = false,
            StartTimeInMinutes = 9 * 60,
            EndTimeInMinutes = 12 * 60,
            IsRecurrence = true,
            RecurrenceType = 'RecursMonthlyNth',
            RecurrenceInterval = 1,
            RecurrenceStartDate = Date.newInstance(2026, 1, 5),
            RecurrenceEndDateOnly = Date.newInstance(2026, 3, 2),
            RecurrenceDayOfWeekMask = 2,
            RecurrenceInstance = 'First'
        );

        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 1, 7, 10, 0, 0)),
            'yearly start occurrence closes hours'
        );
        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2027, 1, 7, 10, 0, 0)),
            'yearly end occurrence closes hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2028, 1, 7, 10, 0, 0)),
            'yearly date after RecurrenceEndDateOnly stays open'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2025, 1, 7, 10, 0, 0)),
            'yearly date before RecurrenceStartDate stays open'
        );

        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 1, 21, 10, 0, 0)),
            'weekly occurrence two weeks later closes hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 1, 14, 10, 0, 0)),
            'off-interval Wednesday stays open'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 2, 18, 10, 0, 0)),
            'weekly date after RecurrenceEndDateOnly stays open'
        );

        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 2, 2, 10, 0, 0)),
            'first Monday morning partial holiday closes hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 2, 2, 13, 0, 0)),
            'first Monday afternoon reopens after the partial holiday'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 2, 9, 10, 0, 0)),
            'second Monday is not the nth occurrence'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 4, 6, 10, 0, 0)),
            'nth date after RecurrenceEndDateOnly stays open'
        );

        Assert.isTrue(
            BusinessHours.isWithin(BusinessHours.defaultHours(), Datetime.newInstanceGmt(2027, 1, 7, 18, 0, 0)),
            '24x7 business hours stay open on a recurring holiday'
        );
    }

    private static BusinessHours weekdayHours(String name) {
        return new BusinessHours(
            Name = name,
            IsActive = true,
            IsDefault = false,
            TimeZoneSidKey = 'GMT',
            MondayStartTime = Time.newInstance(9, 0, 0, 0),
            MondayEndTime = Time.newInstance(17, 0, 0, 0),
            TuesdayStartTime = Time.newInstance(9, 0, 0, 0),
            TuesdayEndTime = Time.newInstance(17, 0, 0, 0),
            WednesdayStartTime = Time.newInstance(9, 0, 0, 0),
            WednesdayEndTime = Time.newInstance(17, 0, 0, 0),
            ThursdayStartTime = Time.newInstance(9, 0, 0, 0),
            ThursdayEndTime = Time.newInstance(17, 0, 0, 0),
            FridayStartTime = Time.newInstance(9, 0, 0, 0),
            FridayEndTime = Time.newInstance(17, 0, 0, 0)
        );
    }
}
