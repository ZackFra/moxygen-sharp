@IsTest
private class CoverageBusinessHoursTest {
    @IsTest
    static void defaultHoursAreTwentyFourSeven() {
        List<BusinessHours> hours = [
            SELECT Id, Name, IsDefault, IsActive, TimeZoneSidKey,
                MondayStartTime, MondayEndTime, SundayStartTime, SundayEndTime
            FROM BusinessHours
            WHERE IsDefault = true
        ];
        Assert.areEqual(1, hours.size(), 'default hours');
        Assert.areEqual(BusinessHours.defaultHours(), hours[0].Id, 'default hours id');
        Assert.areEqual(true, hours[0].IsActive, 'default hours active');
        Assert.areEqual('America/Los_Angeles', hours[0].TimeZoneSidKey, 'default timezone');
        Assert.areEqual(Time.newInstance(0, 0, 0, 0), hours[0].MondayStartTime, 'monday start midnight');
        Assert.areEqual(Time.newInstance(0, 0, 0, 0), hours[0].MondayEndTime, 'monday end midnight');
        Assert.areEqual(Time.newInstance(0, 0, 0, 0), hours[0].SundayStartTime, 'sunday start midnight');
        Assert.areEqual(Time.newInstance(0, 0, 0, 0), hours[0].SundayEndTime, 'sunday end midnight');

        Datetime mondayMorning = Datetime.newInstanceGmt(2026, 1, 5, 18, 0, 0);
        Datetime mondayNight = Datetime.newInstanceGmt(2026, 1, 6, 6, 0, 0);
        Assert.isTrue(BusinessHours.isWithin(hours[0].Id, mondayMorning), '24x7 includes weekday morning');
        Assert.isTrue(BusinessHours.isWithin(hours[0].Id, mondayNight), '24x7 includes weekday night');
        Assert.isTrue(BusinessHours.isWithin(hours[0].Id, Datetime.now()), '24x7 includes now');
        Assert.areEqual('MondayStartTime', BusinessHours.MondayStartTime.getDescribe().getName(), 'monday start token');
        Assert.areEqual('TimeZoneSidKey', BusinessHours.TimeZoneSidKey.getDescribe().getName(), 'timezone token');
    }

    @IsTest
    static void weekdayWindowHonorsTimezoneAndActiveFlag() {
        BusinessHours weekday = new BusinessHours(
            Name = 'Weekday support',
            IsActive = true,
            IsDefault = false,
            TimeZoneSidKey = 'America/Los_Angeles',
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
        insert weekday;

        Datetime inside = Datetime.newInstanceGmt(2026, 1, 5, 18, 0, 0);
        Datetime outside = Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0);
        Datetime closing = Datetime.newInstanceGmt(2026, 1, 6, 1, 0, 0);
        Datetime weekend = Datetime.newInstanceGmt(2026, 1, 3, 18, 0, 0);
        Assert.isTrue(BusinessHours.isWithin(weekday.Id, inside), '10:00 Pacific is inside');
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, outside), '02:00 Pacific is outside');
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, closing), '17:00 Pacific close is exclusive');
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, weekend), 'Saturday is closed');

        weekday.IsActive = false;
        update weekday;
        Assert.isFalse(BusinessHours.isWithin(weekday.Id, inside), 'inactive hours are closed');

        Boolean missingThrew = false;
        try {
            BusinessHours.isWithin(BusinessHours.defaultHours(), null);
        } catch (Exception ignored) {
            missingThrew = true;
        }
        Assert.isTrue(missingThrew, 'null target throws');
    }

    @IsTest
    static void addDiffAndNextStartDateFollowWeekdayWindow() {
        BusinessHours weekday = new BusinessHours(
            Name = 'Gmt weekday',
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
        insert weekday;

        Datetime mondayMorning = Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0);
        Datetime mondayClose = Datetime.newInstanceGmt(2026, 1, 5, 16, 0, 0);
        Datetime fridayEvening = Datetime.newInstanceGmt(2026, 1, 2, 18, 0, 0);
        Datetime mondayOpen = Datetime.newInstanceGmt(2026, 1, 5, 9, 0, 0);

        Assert.areEqual(mondayMorning, BusinessHours.nextStartDate(weekday.Id, mondayMorning), 'already open');
        Assert.areEqual(mondayOpen, BusinessHours.nextStartDate(weekday.Id, fridayEvening), 'weekend rolls to Monday');

        Datetime added = BusinessHours.add(weekday.Id, mondayClose, 2 * 60 * 60 * 1000);
        Assert.areEqual(Datetime.newInstanceGmt(2026, 1, 6, 10, 0, 0), added, 'add crosses overnight close');
        Assert.areEqual(added, BusinessHours.addGmt(weekday.Id, mondayClose, 2 * 60 * 60 * 1000), 'addGmt matches add');

        Long sameDay = BusinessHours.diff(weekday.Id, mondayMorning, mondayClose);
        Assert.areEqual(6 * 60 * 60 * 1000, sameDay, 'same-day business diff');
        Long acrossWeekend = BusinessHours.diff(
            weekday.Id,
            Datetime.newInstanceGmt(2026, 1, 2, 16, 0, 0),
            Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0)
        );
        Assert.areEqual(2 * 60 * 60 * 1000, acrossWeekend, 'weekend is excluded from diff');
    }

    @IsTest
    static void abortJobMarksQueuedAsyncWork() {
        Test.startTest();
        Id queueableId = System.enqueueJob(new CoverageQueueable());
        System.abortJob(queueableId);
        AsyncApexJob abortedQueueable = [SELECT Status FROM AsyncApexJob WHERE Id = :queueableId];
        Assert.areEqual('Aborted', abortedQueueable.Status, 'queueable aborted');

        Id triggerId = System.schedule('Business hours abort', '0 0 0 * * ?', new CoverageScheduler());
        Assert.areEqual(1, [SELECT COUNT() FROM CronTrigger WHERE Id = :triggerId], 'cron trigger exists');
        Assert.isNotNull(triggerId, 'schedule still returns cron trigger id');
        System.abortJob(triggerId);
        Assert.areEqual(0, [SELECT COUNT() FROM CronTrigger WHERE Id = :triggerId], 'cron trigger removed');
        Assert.areEqual(0, [SELECT COUNT() FROM CronJobDetail WHERE Name = 'Business hours abort'], 'cron detail removed');
        Boolean again = false;
        try { System.abortJob(triggerId); } catch (StringException e) { again = true; }
        Assert.isTrue(again, 'second abort fails');
        AsyncApexJob abortedScheduled = [SELECT Status FROM AsyncApexJob WHERE CronTriggerId = :triggerId];
        Assert.areEqual('Aborted', abortedScheduled.Status, 'scheduled job aborted');
        Test.stopTest();

        AsyncApexJob queueableAfter = [SELECT Status FROM AsyncApexJob WHERE Id = :queueableId];
        Assert.areEqual('Aborted', queueableAfter.Status, 'aborted queueable stays aborted');
        AsyncApexJob scheduledAfter = [SELECT Status FROM AsyncApexJob WHERE CronTriggerId = :triggerId];
        Assert.areEqual('Aborted', scheduledAfter.Status, 'aborted scheduled job stays aborted');
    }
}
