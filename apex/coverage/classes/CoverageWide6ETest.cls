@IsTest
private class CoverageWide6ETest {
    @IsTest
    static void stringsFollowJava() {
        System.assertEquals(2, 'abcd'.lastIndexOf('cd', 2));
        System.assertEquals(2, 'abcd'.lastIndexOfIgnoreCase('CD', 2));
        System.assertEquals(2, 'ab'.lastIndexOf('', 5));
        System.assertEquals('-a-b-', 'ab'.replace('', '-'));
        String big = 'x'.repeat(6000000);
        try {
            String twice = big + big;
            System.assert(false, 'expected a StringException');
        } catch (StringException e) {
            System.assert(e.getMessage().contains('10000000'));
        }
        try {
            big += big;
            System.assert(false, 'expected a StringException');
        } catch (StringException e) {
            System.assert(e.getMessage().contains('10000000'));
        }
    }

    @IsTest
    static void jsonAndRegex() {
        String deep = '['.repeat(100) + ']'.repeat(100);
        System.assertNotEquals(null, JSON.deserializeUntyped(deep));
        System.assertEquals(1, ((String) JSON.deserializeUntyped('"\\ud800"')).length());
        JSONParser p = JSON.createParser('{"\\ud800":"\\ud800"}');
        p.nextToken();
        p.nextToken();
        System.assertEquals(1, p.getText().length());
        System.assert(Pattern.matches('(?iu)s', '\u017F'));
        System.assert(Pattern.matches('(?iu)[a-z]', '\u017F'));
        System.assert(Pattern.matches('(?iu)(?<sname>\\p{IsAlphabetic})', 'a'));
    }

    @IsTest
    static void listsAndRows() {
        List<Object> items = new List<Object>{ Id.valueOf('001000000000001') };
        System.assert(!items.contains('nope'));
        System.assert(!items.contains('001000000000001'));
        System.assert(items.contains('001000000000001AAA'));
        TimeZone.getTimeZone('Asia/Tokyo');
        System.assertEquals('GMT', TimeZone.getTimeZone('asia/tokyo').getID());
        Account a = new Account(Name = 'a');
        insert a;
        Account row = [SELECT Id FROM Account WHERE Id = :a.Id];
        try {
            row.getSObjects('Contacts');
            System.assert(false, 'expected an SObjectException');
        } catch (SObjectException e) {
            System.assert(e.getMessage().contains('Contacts'));
        }
        row = [SELECT Id, (SELECT Id FROM Contacts) FROM Account WHERE Id = :a.Id];
        System.assertEquals(null, row.getSObjects('Contacts'));
    }

    @IsTest
    static void mergeGivesOneResult() {
        List<Account> rows = new List<Account>{ new Account(Name = 'a'), new Account(Name = 'b'), new Account(Name = 'c') };
        insert rows;
        List<Database.MergeResult> results = Database.merge(rows[0], new List<Account>{ rows[1], rows[2] }, true);
        System.assertEquals(1, results.size());
        System.assertEquals(2, results[0].getMergedRecordIds().size());
    }

    @IsTest
    static void schemaAndRecords() {
        System.assert(!AccountHistory.SObjectType.getDescribe().isCreateable());
        System.assert(User.TimeZoneSidKey.getDescribe().getPicklistValues().size() > 300);
        TimeSlot slot = (TimeSlot) JSON.deserialize('{"StartTime":3600000}', TimeSlot.class);
        System.assertEquals(1, slot.StartTime.hour());
        OperatingHours hours = new OperatingHours(Name = 'h');
        insert hours;
        slot = new TimeSlot(OperatingHoursId = hours.Id, DayOfWeek = 'Monday', StartTime = Time.newInstance(9, 0, 0, 0), EndTime = Time.newInstance(10, 0, 0, 0));
        insert slot;
        System.assertEquals('Normal', [SELECT Type FROM TimeSlot WHERE Id = :slot.Id].Type);
        EmailMessage mail = new EmailMessage(Subject = 's');
        insert mail;
        insert new Attachment(ParentId = mail.Id, Name = 'n', Body = Blob.valueOf('b'));
        System.assert([SELECT HasAttachment FROM EmailMessage WHERE Id = :mail.Id].HasAttachment);
    }

    @IsTest
    static void deletedPermissionSet() {
        PermissionSet ps = new PermissionSet(Name = 'W6E', Label = 'W6E');
        insert ps;
        delete ps;
        Database.SaveResult r = Database.insert(new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = ps.Id), false);
        System.assert(!r.isSuccess());
    }

    @IsTest
    static void libraries() {
        System.assertEquals(3, [SELECT COUNT() FROM ContentWorkspacePermission]);
        ContentWorkspace w = new ContentWorkspace(Name = 'W6E');
        insert w;
        Id root = [SELECT RootContentFolderId FROM ContentWorkspace WHERE Id = :w.Id].RootContentFolderId;
        System.assertNotEquals(null, root);
        System.assertEquals(1, [SELECT COUNT() FROM ContentWorkspaceMember WHERE ContentWorkspaceId = :w.Id]);
        insert new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('b'), FirstPublishLocationId = w.Id);
        System.assertEquals(1, [SELECT COUNT() FROM ContentFolderMember WHERE ParentContentFolderId = :root]);
    }

    @IsTest
    static void communityApis() {
        try {
            System.UserManagement.initSelfRegistration(Auth.VerificationMethod.EMAIL, new User());
            System.assert(false, 'expected a NoAccessException');
        } catch (NoAccessException e) {
            System.assertEquals('Failed to get network info.', e.getMessage());
        }
        System.assert(!System.UserManagement.verifySelfRegistration(Auth.VerificationMethod.EMAIL, 'i', '1', '/').success);
        System.assert(System.UserManagement.sendAsyncEmailConfirmation(UserInfo.getUserId(), null, null, '/'));
        ConnectApi.NavigationMenuItem item = new ConnectApi.NavigationMenuItem();
        item.Label = 'Home';
        ConnectApi.NavigationMenuItemCollection menu = new ConnectApi.NavigationMenuItemCollection();
        menu.menuItems.add(item);
        System.assertEquals('Home', menu.menuItems[0].label);
        try {
            ConnectApi.NavigationMenu.getCommunityNavigationMenu(null, null, 'm', ConnectApi.PublishStatus.Live, false, true, new List<ConnectApi.NavigationMenuItemType>());
            System.assert(false, 'expected an exception');
        } catch (Exception e) {
            System.assert(e.getMessage().contains('ConnectApi'));
        }
    }
}
