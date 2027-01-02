@IsTest
private class CoverageWide4BTest {
    enum SObjectType { FIRST, SECOND }

    class Holder {
        final Integer size;
        { size = 3; }
        Integer readSize() { return size; }
    }

    static SObjectType pick() { return SObjectType.SECOND; }

    @IsTest static void languageShapes() {
        System.assertEquals(3, new Holder().readSize());
        System.assertEquals('SECOND', pick().name());
        Map<String, Object> row = new Map<String, Object>{ 'k' => 'v', 'id' => UserInfo.getUserId() };
        System.assertEquals('v', (String) row.get('k'));
        List<User> users = [SELECT Id FROM User WHERE Id = :(Id) row.get('id')];
        System.assertEquals(1, users.size());
    }

    @IsTest static void stdlibAdditions() {
        Id me = UserInfo.getUserId();
        System.assert(me.startsWith('005'));
        System.assertEquals('005', me.left(3));
        System.assert(String.isNotBlank(System.DomainCreator.getLightningHostname()));
        System.assert(DomainCreator.getVisualforceHostname('c').contains('--c.'));
        Messaging.CustomNotification note = new Messaging.CustomNotification();
        note.setTargetId(me);
        note.setSenderId(me);
    }

    @IsTest static void codePointEscapes() {
        System.assertEquals('b', 'ab'.replaceAll('\\x{61}', ''));
        System.assertEquals('ab', 'a\u200Bb\uFEFF'.replaceAll('[\\x{200B}-\\x{200F}\\x{FEFF}]', ''));
        String emoji = String.fromCharArray(new List<Integer>{ 55357, 56832 });
        String other = String.fromCharArray(new List<Integer>{ 55358, 56640 });
        System.assertEquals('x' + other, ('x' + emoji + other).replaceAll('[\\x{1F600}-\\x{1F64F}]', ''));
        System.assertEquals('x', ('x' + emoji + other).replaceAll('[\\x{1F300}-\\x{1FAFF}]', ''));
    }

    @IsTest static void blankNumberInValidation() {
        insert new CoverageRule__c(Name = 'blank rating');
        insert new CoverageRule__c(Name = 'good rating', Rating__c = 3);
        Database.SaveResult bad = Database.insert(new CoverageRule__c(Name = 'bad rating', Rating__c = 0), false);
        System.assert(!bad.isSuccess());
    }

    static String hostOf(DomainSite site) { return site.Domain.Domain; }

    @IsTest static void fieldAccessShapes() {
        System.assertEquals(UserInfo.getUserName(), [SELECT Username FROM User WHERE Id = :UserInfo.getUserId()].username);
        Domain d = new Domain();
        d.Domain = 'example.com';
        DomainSite site = new DomainSite();
        site.Domain = d;
        System.assertEquals('example.com', hostOf(site));
        System.assertNotEquals(null, Auth.SessionManagement.finishLoginFlow());
    }

    @IsTest static void recordDefaults() {
        Lead l = new Lead(LastName = 'wide4b', Company = 'x');
        insert l;
        Lead stored = [SELECT Company, DoNotCall FROM Lead WHERE Id = :l.Id];
        System.assertEquals(String.valueOf(UserInfo.getUserId()), stored.Company);
        System.assertEquals(false, stored.DoNotCall);
        System.assertEquals(32000, Contact.Description.getDescribe().getLength());
    }

    @IsTest static void profileUserType() {
        System.assertEquals(1, [SELECT COUNT() FROM Profile WHERE PermissionsModifyAllData = TRUE AND UserType = 'Standard']);
        System.assertEquals(1, [SELECT Id FROM PermissionSet WHERE IsOwnedByProfile = true AND IsCustom = false
            AND Profile.UserType = 'Standard' AND Profile.UserLicense.LicenseDefinitionKey = 'SFDC'
            AND PermissionsModifyAllData = false AND PermissionsApiEnabled = true AND PermissionsEditTask = true
            AND PermissionsActivateContract = false ORDER BY Profile.CreatedDate, ProfileId LIMIT 1].size());
    }

    @IsTest static void orgGroup() {
        Group everyone = [SELECT Id, DeveloperName FROM Group WHERE Type = 'Organization' LIMIT 1];
        System.assertEquals('AllInternalUsers', everyone.DeveloperName);
    }

    @IsTest static void flowEmail() {
        Flow.Interview.createInterview('Cov_Email', new Map<String, Object>()).start();
        System.assertEquals(1, Limits.getEmailInvocations());
    }

    @IsTest static void queuesAndEntities() {
        Group q = [SELECT Id, Name FROM Group WHERE Type = 'Queue' AND DeveloperName = 'Cov_Queue'];
        System.assertEquals('Cov Queue', q.Name);
        QueueSobject link = [SELECT SobjectType FROM QueueSobject WHERE QueueId = :q.Id];
        System.assertEquals('Case', link.SobjectType);
        System.assertEquals('x+/=&<', 'x&#43;&#x2F;&#61;&amp;&lt;'.unescapeHtml4());
    }
}
