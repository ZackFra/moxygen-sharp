@IsTest
private class CoverageHolidayAssignTest {
    // Holiday affiliation is stored in BusinessHoursSettings metadata, not on
    // the Holiday sObject. A holiday named in that metadata applies only to the
    // BusinessHours records it lists. A holiday with no association metadata
    // still applies to every non-24-hour BusinessHours record.

    @IsTest
    static void associatedHolidayClosesOnlyNamedBusinessHours() {
        BusinessHours associated = weekdayHours('Coverage Associated Hours');
        BusinessHours other = weekdayHours('Coverage Other Hours');
        insert associated;
        insert other;
        insert new Holiday(
            Name = 'Associated Founders Day',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true
        );

        Datetime mondayMorning = Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0);
        Datetime tuesdayOpen = Datetime.newInstanceGmt(2026, 1, 6, 9, 0, 0);
        Assert.isFalse(
            BusinessHours.isWithin(associated.Id, mondayMorning),
            'associated holiday closes the named weekday hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(other.Id, mondayMorning),
            'associated holiday leaves a different weekday hours record open'
        );
        Assert.areEqual(
            tuesdayOpen,
            BusinessHours.nextStartDate(associated.Id, mondayMorning),
            'associated holiday shifts next start on the named hours'
        );
        Assert.areEqual(
            mondayMorning,
            BusinessHours.nextStartDate(other.Id, mondayMorning),
            'unassociated weekday hours stay open at the holiday morning'
        );

        Datetime added = BusinessHours.add(
            associated.Id,
            Datetime.newInstanceGmt(2026, 1, 5, 16, 0, 0),
            2 * 60 * 60 * 1000
        );
        Assert.areEqual(
            Datetime.newInstanceGmt(2026, 1, 6, 11, 0, 0),
            added,
            'add skips the associated holiday on the named hours'
        );
        Datetime otherAdded = BusinessHours.add(
            other.Id,
            Datetime.newInstanceGmt(2026, 1, 5, 16, 0, 0),
            2 * 60 * 60 * 1000
        );
        Assert.areEqual(
            Datetime.newInstanceGmt(2026, 1, 6, 10, 0, 0),
            otherAdded,
            'add does not skip the associated holiday on other weekday hours'
        );
    }

    @IsTest
    static void associatedHolidayLeavesTwentyFourHourHoursOpen() {
        BusinessHours allDay = twentyFourHourHours('Coverage Associated 24 Hour');
        insert allDay;
        insert new Holiday(
            Name = 'Associated Founders Day',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true
        );

        Assert.isTrue(
            BusinessHours.isWithin(allDay.Id, Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0)),
            '24-hour business hours stay open on an associated holiday'
        );
        Assert.isTrue(
            BusinessHours.isWithin(BusinessHours.defaultHours(), Datetime.newInstanceGmt(2026, 1, 5, 18, 0, 0)),
            'default 24x7 business hours stay open on an associated holiday'
        );
    }

    @IsTest
    static void unassociatedHolidayStillClosesWeekdayHours() {
        BusinessHours first = weekdayHours('Coverage Unassociated Hours A');
        BusinessHours second = weekdayHours('Coverage Unassociated Hours B');
        insert first;
        insert second;
        insert new Holiday(
            Name = 'Unassociated Company Day',
            ActivityDate = Date.newInstance(2026, 1, 5),
            IsAllDay = true
        );

        Datetime mondayMorning = Datetime.newInstanceGmt(2026, 1, 5, 10, 0, 0);
        Assert.isFalse(
            BusinessHours.isWithin(first.Id, mondayMorning),
            'holiday without association metadata closes the first weekday hours'
        );
        Assert.isFalse(
            BusinessHours.isWithin(second.Id, mondayMorning),
            'holiday without association metadata closes the second weekday hours'
        );
        Assert.isTrue(
            BusinessHours.isWithin(BusinessHours.defaultHours(), Datetime.newInstanceGmt(2026, 1, 5, 18, 0, 0)),
            '24x7 business hours stay open on an unassociated holiday'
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

    private static BusinessHours twentyFourHourHours(String name) {
        Time midnight = Time.newInstance(0, 0, 0, 0);
        return new BusinessHours(
            Name = name,
            IsActive = true,
            IsDefault = false,
            TimeZoneSidKey = 'GMT',
            SundayStartTime = midnight,
            SundayEndTime = midnight,
            MondayStartTime = midnight,
            MondayEndTime = midnight,
            TuesdayStartTime = midnight,
            TuesdayEndTime = midnight,
            WednesdayStartTime = midnight,
            WednesdayEndTime = midnight,
            ThursdayStartTime = midnight,
            ThursdayEndTime = midnight,
            FridayStartTime = midnight,
            FridayEndTime = midnight,
            SaturdayStartTime = midnight,
            SaturdayEndTime = midnight
        );
    }
}
