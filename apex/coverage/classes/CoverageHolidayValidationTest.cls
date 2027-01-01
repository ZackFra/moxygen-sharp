@IsTest
private class CoverageHolidayValidationTest {
    @IsTest
    static void recurringHolidayRequiresFieldsForItsType() {
        Holiday missingType = new Holiday(
            Name = 'Missing type',
            IsAllDay = true,
            IsRecurrence = true,
            RecurrenceStartDate = Date.newInstance(2026, 1, 7),
            RecurrenceInterval = 1
        );

        Boolean thrown = false;
        try {
            insert missingType;
        } catch (DmlException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('RecurrenceType'), 'recurring holiday requires RecurrenceType');
        }
        Assert.isTrue(thrown, 'recurring holiday without RecurrenceType is rejected');

        Holiday missingMask = new Holiday(
            Name = 'Missing weekday',
            IsAllDay = true,
            IsRecurrence = true,
            RecurrenceType = 'RecursWeekly',
            RecurrenceStartDate = Date.newInstance(2026, 1, 7),
            RecurrenceInterval = 1
        );
        thrown = false;
        try {
            insert missingMask;
        } catch (DmlException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('RecurrenceDayOfWeekMask'), 'weekly holiday requires a weekday mask');
        }
        Assert.isTrue(thrown, 'weekly holiday without a weekday mask is rejected');

        Database.SaveResult partial = Database.insert(missingMask, false);
        Assert.isFalse(partial.isSuccess(), 'allOrNone false returns the recurrence error');
        Assert.areEqual('REQUIRED_FIELD_MISSING', partial.getErrors()[0].getStatusCode(), 'missing recurrence field status');
    }

    @IsTest
    static void recurrenceFlagCannotChangeOnUpdate() {
        Holiday companyDay = new Holiday(
            Name = 'Company Day',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true,
            IsRecurrence = false
        );
        insert companyDay;

        companyDay.IsRecurrence = true;
        companyDay.RecurrenceType = 'RecursYearly';
        companyDay.RecurrenceStartDate = Date.newInstance(2026, 1, 5);
        companyDay.RecurrenceInterval = 1;
        companyDay.RecurrenceDayOfMonth = 5;
        companyDay.RecurrenceMonthOfYear = 'January';

        Boolean thrown = false;
        try {
            update companyDay;
        } catch (DmlException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('IsRecurrence'), 'IsRecurrence stays read only on update');
        }
        Assert.isTrue(thrown, 'changing IsRecurrence on update is rejected');
    }

    @IsTest
    static void nextOccurrenceDateFollowsRecurringHoliday() {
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

        Holiday oneTime = new Holiday(
            Name = 'One time',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true,
            IsRecurrence = false
        );
        insert oneTime;

        Holiday storedYearly = [SELECT NextOccurrenceDate FROM Holiday WHERE Id = :yearly.Id];
        Holiday storedOneTime = [SELECT NextOccurrenceDate FROM Holiday WHERE Id = :oneTime.Id];
        Assert.areEqual(null, storedOneTime.NextOccurrenceDate, 'one-time holiday has no next occurrence');
        Assert.isNotNull(storedYearly.NextOccurrenceDate, 'recurring holiday has a next occurrence');
        Assert.areEqual(7, storedYearly.NextOccurrenceDate.day(), 'yearly occurrence stays on day 7');
        Assert.areEqual(1, storedYearly.NextOccurrenceDate.month(), 'yearly occurrence stays in January');
        if (Date.today() <= Date.newInstance(Date.today().year(), 1, 7)) {
            Assert.areEqual(Date.newInstance(Date.today().year(), 1, 7), storedYearly.NextOccurrenceDate, 'next yearly occurrence is this January 7');
        } else {
            Assert.areEqual(Date.newInstance(Date.today().year() + 1, 1, 7), storedYearly.NextOccurrenceDate, 'next yearly occurrence rolls to next January 7');
        }
    }
}
