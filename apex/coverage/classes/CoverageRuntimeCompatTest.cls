@IsTest
private class CoverageRuntimeCompatTest {
    virtual class RtBase {
        public String zeta = 'z';
        public Integer alpha = 1;
        public String self() { return String.valueOf(this); }
    }
    class RtDerived extends RtBase {
        public String mid = 'm';
        public String blank;
        public Boolean flag = true;
    }
    class RtEmpty {}
    class RtHolder {
        public List<String> items = new List<String>{'a', 'b'};
        public Set<Integer> ids = new Set<Integer>{1};
        public Map<String, Integer> pairs = new Map<String, Integer>{'k' => 1};
        public RtEmpty nested = new RtEmpty();
    }
    virtual class RtBuilder {
        public virtual override String toString() { return 'ab'; }
        public String getStringValue() { return toString(); }
    }
    virtual class RtJoined extends RtBuilder {
        public override String toString() { return 'a,b'; }
    }
    class RtLeaf extends RtJoined {}
    class RtJob implements Schedulable {
        public void execute(SchedulableContext context) {}
    }

    @IsTest
    static void userClassesFormatFields() {
        Assert.areEqual('RtBase:[alpha=1, zeta=z]', new RtBase().self());
        Assert.areEqual('RtDerived:[RtBase.alpha=1, RtBase.zeta=z, blank=null, flag=true, mid=m]', new RtDerived().self());
        Assert.areEqual('RtEmpty:[]', '' + new RtEmpty());
        Assert.areEqual('RtEmpty:[]', new RtEmpty().toString());
        Assert.areEqual('RtHolder:[ids={1}, items=(a, b), nested=RtEmpty:[], pairs={k=1}]', String.valueOf(new RtHolder()));
    }

    @IsTest
    static void collectionsAndOverridesFormat() {
        Assert.areEqual('x(Integer)', 'x' + new List<Type>{Integer.class});
        Assert.areEqual('a,b', new RtJoined().getStringValue());
        RtBuilder builder = new RtLeaf();
        Assert.areEqual('a,b', builder.toString());
        Assert.areEqual('a,b!', builder + '!');
        Assert.areEqual('a,b', String.valueOf(builder));
    }

    @IsTest
    static void multilineQueriesParse() {
        insert new Account(Name='Kept');
        Account dropped = new Account(Name='Dropped');
        insert dropped;
        insert new Contact(LastName='Child', AccountId=dropped.Id);
        String last = 'Child';
        List<Account> rows = [
            SELECT Id, Name
            FROM Account
            WHERE
                Name != 'Other'
                AND Id NOT IN (
                    SELECT AccountId
                    FROM Contact
                    WHERE LastName = :last
                )
            WITH SYSTEM_MODE
            ORDER BY Name
        ];
        Assert.areEqual(1, rows.size());
        Assert.isTrue(rows[0].Name.startsWith('Kept'));

        List<AuthSession> sessions = [
            SELECT
                Id,
                LoginHistory.Application,
                LoginHistory.Browser,
                LoginHistory.Platform,
                LoginHistory.UserId,
                LoginHistoryId,
                LoginType,
                LogoutUrl,
                ParentId,
                SessionSecurityLevel,
                SessionType,
                SourceIp,
                UsersId
            FROM AuthSession
            LIMIT 3
        ];
        Assert.isNotNull(sessions);

        Integer children = 0;
        for (SObject child : [SELECT Id, (SELECT Id FROM Contacts) FROM Account WHERE Name LIKE 'Kept%'][0].getSObjects('Contacts')) children++;
        Assert.areEqual(0, children);
    }

    @IsTest
    static void metadataCatalogQueries() {
        List<FieldDefinition> lookups = [
            SELECT
                EntityDefinition.DeveloperName,
                DeveloperName,
                RelationshipName
            FROM FieldDefinition
            WHERE
                EntityDefinition.DeveloperName = 'Contact'
                AND RelationshipName = 'Account'
        ];
        Assert.areEqual(1, lookups.size());
        Assert.areEqual('Contact', lookups[0].EntityDefinition.DeveloperName);

        EntityDefinition entity = [
            SELECT
                QualifiedApiName,
                (
                    SELECT DeveloperName
                    FROM Fields
                    WHERE QualifiedApiName = 'Industry'
                )
            FROM EntityDefinition
            WHERE QualifiedApiName = 'Account'
        ];
        Assert.areEqual(1, entity.getSObjects('Fields').size());
    }

    @IsTest
    static void apexClassBodyIsSeeded() {
        ApexClass row = [SELECT Name, Body FROM ApexClass WHERE Name = 'CoverageRuntimeCompatTest'];
        Assert.isTrue(row.Body.contains('apexClassBodyIsSeeded'));
    }

    @IsTest
    static void missingMapEntryIsNull() {
        Map<String, Boolean> seen = new Map<String, Boolean>();
        String key = 'k';
        Boolean result = seen.get(key);
        Assert.isTrue(result == null);
        if (result == null) {
            result = true;
        }
        Assert.isTrue(result != null);
        Assert.isTrue(result);
    }

    @IsTest
    static void truncatedJsonAndCron() {
        String message;
        try {
            JSON.deserializeUntyped('[{"a":{');
        } catch (JSONException e) {
            message = e.getMessage();
        }
        Assert.isTrue(message.startsWith('Unexpected end-of-input'), message);

        Test.startTest();
        Id job = System.schedule('rt compat', '0 0 0 28 5 ? 2099', new RtJob());
        Test.stopTest();
        CronTrigger cron = [SELECT TimesTriggered, NextFireTime FROM CronTrigger WHERE Id = :job];
        Assert.areEqual(0, cron.TimesTriggered);
        Assert.areEqual('2099-05-28 00:00:00', cron.NextFireTime.format('yyyy-MM-dd HH:mm:ss'));
    }

    @IsTest
    static void triggerTextInLiteralsIsKept() {
        Assert.areEqual('Trigger.new is null', 'Trigger.new is null');
    }

    @IsTest
    static void cacheIsolationA() {
        Assert.isNull(Cache.Org.getPartition('local.Coverage').get('rtcompat'));
        Cache.Org.getPartition('local.Coverage').put('rtcompat', 'a');
    }

    @IsTest
    static void cacheIsolationB() {
        Assert.isNull(Cache.Org.getPartition('local.Coverage').get('rtcompat'));
        Cache.Org.getPartition('local.Coverage').put('rtcompat', 'b');
    }
    @IsTest
    static void metadataRelationshipsResolve() {
        String target = 'Account';
        List<CoverageMetaLink__mdt> rows = [
            SELECT DeveloperName
            FROM CoverageMetaLink__mdt
            WHERE
                Target__r.QualifiedApiName = :target
                AND Parent__r.DeveloperName = 'Default'
        ];
        Assert.areEqual(1, rows.size());
        Assert.areEqual(0, [SELECT Id FROM CoverageMeta__mdt WHERE Id NOT IN (SELECT Parent__c FROM CoverageMetaLink__mdt WHERE DeveloperName = 'Linked')].size());
    }
    @IsTest
    static void nullValuesCastsAndTriggerTypes() {
        Object missing = null;
        Assert.isNull(String.valueOf(missing));
        Assert.areEqual('5', String.valueOf(5));
        Object value = new RtEmpty();
        String message;
        try {
            Datetime check = (Datetime) value;
        } catch (TypeException e) {
            message = e.getMessage();
        }
        Assert.isTrue(message.startsWith('Invalid conversion from runtime type '), message); Assert.isTrue(message.endsWith('RtEmpty to Datetime'), message);
        RtItem__c item = new RtItem__c(Name='x');
        insert item;
        Assert.areEqual('RtItem__c', [SELECT Name FROM RtItem__c WHERE Id = :item.Id].Name);
    }
    @IsTest
    static void qualifiedSubqueryAndDoubleCast() {
        Account a = new Account(Name='Agg', NumberOfEmployees=4);
        insert a;
        insert new Contact(LastName='Kid', AccountId=a.Id);
        Account row = [SELECT Id, (SELECT LastName FROM Account.Contacts) FROM Account WHERE Id = :a.Id];
        Assert.areEqual(1, row.Contacts.size());
        List<AggregateResult> sums = [SELECT SUM(NumberOfEmployees) total FROM Account WHERE Id = :a.Id];
        Double total = (Double) sums[0].get('total');
        Assert.areEqual(4, total);
    }
}
