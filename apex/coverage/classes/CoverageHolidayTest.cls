@IsTest
private class CoverageHolidayTest {
    // Recurring Holiday rows expand from RecurrenceType and the related
    // recurrence fields into the dates BusinessHours closes. A blank
    // RecurrenceEndDateOnly continues until the evaluated dates end.
    // Salesforce does not expose the Holiday-to-BusinessHours junction on the
    // Holiday sObject. A Holiday with no BusinessHoursSettings association still
    // suspends every non-24-hour BusinessHours record in this runtime.
    // Business hours set to 24 hours stay open on holidays.

    @IsTest
    static void holidayRecordsAreQueryableAndInsertable() {
        List<Holiday> seeded = [SELECT Id FROM Holiday];
        Assert.areEqual(0, seeded.size(), 'holidays are not seeded');

        Holiday companyDay = new Holiday(
            Name = 'Company Day',
            Description = 'Office closed',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true,
            IsRecurrence = false
        );
        insert companyDay;

        Holiday stored = [
            SELECT Id, Name, Description, ActivityDate, IsAllDay, IsRecurrence,
                StartTimeInMinutes, EndTimeInMinutes
            FROM Holiday
            WHERE Id = :companyDay.Id
        ];
        Assert.areEqual('Company Day', stored.Name, 'holiday name');
        Assert.areEqual('Office closed', stored.Description, 'holiday description');
        Assert.areEqual(Date.newInstance(2026, 1, 5), stored.ActivityDate, 'holiday date');
        Assert.areEqual(true, stored.IsAllDay, 'all day flag');
        Assert.areEqual(false, stored.IsRecurrence, 'one-time holiday');
        Assert.isTrue(String.valueOf(stored.Id).startsWith('0C0'), 'holiday id prefix');
        Assert.areEqual('Holiday', Holiday.SObjectType.getDescribe().getName(), 'holiday describe');
        Assert.areEqual('0C0', Holiday.SObjectType.getDescribe().getKeyPrefix(), 'holiday key prefix');
        Assert.areEqual('ActivityDate', Holiday.ActivityDate.getDescribe().getName(), 'activity date token');
        Assert.areEqual('StartTimeInMinutes', Holiday.StartTimeInMinutes.getDescribe().getName(), 'start minutes token');
        Assert.areEqual('IsAllDay', Holiday.IsAllDay.getDescribe().getName(), 'all day token');
    }

    @IsTest
    static void allDayHolidaySuspendsBusinessHours() {
        BusinessHours weekday = weekdayHours('Holiday weekday');
        insert weekday;
        insert new Holiday(
            Name = 'Founders Day',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true
        );

        Datetime mondayMorning = Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0);
        Datetime tuesdayMorning = Datetime.newInstanceGmt(2026, 1, 6, 10, 0, 0);
        Datetime tuesdayOpen = Datetime.newInstanceGmt(2026, 1, 6, 9, 0, 0);
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, mondayMorning), 'all-day holiday closes weekday');
        Assert.isTrue(BusinessHours.isWithin(weekday.Id, tuesdayMorning), 'next weekday stays open');
        Assert.areEqual(tuesdayOpen, BusinessHours.nextStartDate(weekday.Id, mondayMorning), 'next start skips holiday');

        Datetime added = BusinessHours.add(weekday.Id, Datetime.newInstanceGmt(2026, 1, 5, 16, 0, 0), 2 * 60 * 60 * 1000);
        Assert.areEqual(Datetime.newInstanceGmt(2026, 1, 6, 11, 0, 0), added, 'add skips the closed holiday');

        Long acrossHoliday = BusinessHours.diff(
            weekday.Id,
            Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0),
            Datetime.newInstanceGmt(2026, 1, 6, 11, 0, 0)
        );
        Assert.areEqual(2 * 60 * 60 * 1000, acrossHoliday, 'holiday hours are excluded from diff');

        Assert.isTrue(
            BusinessHours.isWithin(BusinessHours.defaultHours(), Datetime.newInstanceGmt(2026, 1, 5, 18, 0, 0)),
            '24x7 business hours stay open on a holiday'
        );
    }

    @IsTest
    static void partialDayHolidayClosesOnlyThatRange() {
        BusinessHours weekday = weekdayHours('Partial holiday weekday');
        insert weekday;
        insert new Holiday(
            Name = 'Afternoon closure',
            ActivityDate = Date.newInstance(2026, 1, 6),
            IsAllDay = false,
            StartTimeInMinutes = 12 * 60,
            EndTimeInMinutes = 13 * 60
        );

        Datetime beforeHoliday = Datetime.newInstanceGmt(2026, 1, 6, 11, 30, 0);
        Datetime duringHoliday = Datetime.newInstanceGmt(2026, 1, 6, 12, 30, 0);
        Datetime afterHoliday = Datetime.newInstanceGmt(2026, 1, 6, 13, 0, 0);
        Assert.isTrue(BusinessHours.isWithin(weekday.Id, beforeHoliday), 'morning remains open');
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, duringHoliday), 'partial holiday closes 12:00-13:00');
        Assert.isTrue(BusinessHours.isWithin(weekday.Id, afterHoliday), 'hours reopen at holiday end');
        Assert.areEqual(afterHoliday, BusinessHours.nextStartDate(weekday.Id, duringHoliday), 'next start is holiday end');

        Datetime added = BusinessHours.add(weekday.Id, Datetime.newInstanceGmt(2026, 1, 6, 11, 0, 0), 2 * 60 * 60 * 1000);
        Assert.areEqual(Datetime.newInstanceGmt(2026, 1, 6, 14, 0, 0), added, 'add skips the partial holiday');

        Long acrossLunch = BusinessHours.diff(
            weekday.Id,
            Datetime.newInstanceGmt(2026, 1, 6, 11, 0, 0),
            Datetime.newInstanceGmt(2026, 1, 6, 14, 0, 0)
        );
        Assert.areEqual(2 * 60 * 60 * 1000, acrossLunch, 'partial holiday is excluded from diff');
    }

    @IsTest
    static void recurringHolidayFieldsAreStoredAndYearlyDatesClose() {
        Holiday yearly = new Holiday(
            Name = 'Yearly shutdown',
            ActivityDate = Date.newInstance(2026, 1, 7),
            IsAllDay = true,
            IsRecurrence = true,
            RecurrenceType = 'RecursYearly',
            RecurrenceInterval = 1,
            RecurrenceStartDate = Date.newInstance(2026, 1, 7),
            RecurrenceDayOfMonth = 7,
            RecurrenceMonthOfYear = 'January'
        );
        insert yearly;

        Holiday stored = [
            SELECT Id, IsRecurrence, RecurrenceType, RecurrenceInterval, RecurrenceStartDate,
                RecurrenceDayOfMonth, RecurrenceMonthOfYear, ActivityDate
            FROM Holiday
            WHERE Id = :yearly.Id
        ];
        Assert.areEqual(true, stored.IsRecurrence, 'recurrence flag stored');
        Assert.areEqual('RecursYearly', stored.RecurrenceType, 'recurrence type stored');
        Assert.areEqual(1, stored.RecurrenceInterval, 'recurrence interval stored');
        Assert.areEqual(Date.newInstance(2026, 1, 7), stored.ActivityDate, 'stored activity date');
        Assert.areEqual('RecurrenceType', Holiday.RecurrenceType.getDescribe().getName(), 'recurrence token');

        BusinessHours weekday = weekdayHours('Recurrence weekday');
        insert weekday;
        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2026, 1, 7, 10, 0, 0)),
            'stored yearly occurrence closes hours'
        );
        Assert.isFalse(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2027, 1, 7, 10, 0, 0)),
            'later yearly occurrence closes hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(weekday.Id, Datetime.newInstanceGmt(2027, 1, 8, 10, 0, 0)),
            'non-occurrence weekday stays open'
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
