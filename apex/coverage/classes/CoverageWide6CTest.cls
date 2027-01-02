@IsTest
private class CoverageWide6CTest {
    interface Picker { String pick(List<Object> v); String pick(List<String> v); }
    class AnyPicker implements Picker {
        public String pick(List<Object> v) { return 'object'; }
        public String pick(List<String> v) { return 'string'; }
    }
    @IsTest static void typedListPicksObjectListOverload() {
        Picker p = new AnyPicker();
        List<Integer> numbers = new List<Integer>{ 1, 2 };
        System.assertEquals('object', p.pick(numbers));
        System.assertEquals('string', p.pick(new List<String>{ 'a' }));
    }
    @IsTest static void afterSaveFlowDoesNotRetriggerItself() {
        FlowItem__c item = new FlowItem__c(Name = 'loop', Kind__c = 'wide6c', Amount__c = 1);
        insert item;
        System.assertEquals(2, [SELECT Amount__c FROM FlowItem__c WHERE Id = :item.Id].Amount__c);
    }
    interface Shape { }
    interface Maker { Object make(Shape s); }
    class Square implements Shape { }
    class Factory implements Maker {
        public Factory Make(Shape s) { return this; }
    }
    static Maker make(String name) { return new Factory(); }

    class Ranked {
        Integer order;
        Ranked(Integer o) { order = o; }
        Boolean before(Ranked other) {
            if (order < other.order) return true;
            return false;
        }
    }

    /**
     * @return -1, 0 or 1
     */
    private static Integer compareValues(Object actual, Object expected) {
        return actual == expected ? 0 : 1;
    }

    @IsTest
    static void comparisonOnTypeNamedField() {
        System.assert(new Ranked(1).before(new Ranked(2)));
        Integer expected = 5;
        System.assertEquals(0, compareValues(expected, 5));
    }

    @IsTest
    static void dataCategoriesAndCommunity() {
        Schema.DataCategoryGroupSobjectTypePair pair = new DataCategoryGroupSobjectTypePair();
        pair.setSobject('KnowledgeArticleVersion');
        pair.setDataCategoryGroupName('g');
        System.assertEquals('g', pair.getDataCategoryGroupName());
        System.assertEquals(0, Schema.describeDataCategoryGroupStructures(new List<DataCategoryGroupSobjectTypePair>{ pair }, false).size());
        try {
            Schema.describeDataCategoryGroups(new List<String>{ 'Account' });
            System.assert(false);
        } catch (InvalidParameterValueException e) {
            System.assert(e.getMessage().contains('Account'));
        }
        try {
            ConnectApi.Community c = ConnectApi.Communities.getCommunity('001000000000001AAA');
            System.assert(false);
        } catch (ConnectApi.ConnectApiException e) {
            System.assert(e.getMessage().contains('communityId'));
        }
        SetupEntityAccess access = [SELECT SetupEntityId, SetupEntity.Name FROM SetupEntityAccess WHERE SetupEntityType = 'ApexClass' AND Parent.Name = 'Coverage_Vault_Admin'];
        System.assertEquals('CoverageWide6CTest', access.SetupEntity.get('Name'));
    }

    @IsTest
    static void spacedOperators() {
        Integer a = 3;
        System.assert(a > = 3);
        System.assert(a < = 3);
        List<List<Integer>> rows = (List<List<Integer>>) JSON.deserialize('[[1]]', List<List<Integer> >.class);
        System.assertEquals(1, rows[0][0]);
    }

    @IsTest
    static void interfaceMethodCase() {
        System.assertNotEquals(null, make('x').make(new Square()));
    }

    @IsTest
    static void conditionalLoopSource() {
        List<Map<String, Object>> days = new List<Map<String, Object>>{ new Map<String, Object>{ 'a' => 1 } };
        Integer n = 0;
        for (Map<String, Object> row : days == null ? new List<Map<String, Object>>() : days) n++;
        System.assertEquals(1, n);
    }

    @IsTest
    static void nestedMapInitializer() {
        Map<String, Object> m = new Map<String, Object>{
            'id' => 'x',
            'live' => new Map<String, Object>{ 'url' => 'u', 'n' => 2 },
            'last' => true
        };
        System.assertEquals('u', ((Map<String, Object>) m.get('live')).get('url'));
        List<String> empty = new List<String>{
            // nothing yet
        };
        System.assert(empty.isEmpty());
    }

    @IsTest
    static void prefixedAttribute() {
        XmlStreamWriter w = new XmlStreamWriter();
        w.writeStartElement(null, 'a', null);
        w.writeAttribute(null, null, 'xsi:type', 'v');
        w.writeEndElement();
        System.assertEquals('<a xsi:type="v"></a>', w.getXmlString());
    }

    @IsTest
    static void entityParticles() {
        EntityParticle p = [SELECT DurableId, DataType, EntityDefinition.QualifiedApiName FROM EntityParticle WHERE EntityDefinition.QualifiedApiName = 'Contact' AND QualifiedApiName = 'Email'];
        System.assertEquals('Contact.Email', p.DurableId);
        System.assertEquals('email', p.DataType);
        System.assertEquals('Contact', p.EntityDefinition.QualifiedApiName);
        System.assertEquals('Contact.Department', [SELECT DurableId FROM EntityParticle WHERE DurableId = 'Contact.Department'].DurableId);
        Set<String> ids = new Set<String>{ 'Account.Name' };
        System.assertEquals(1, [SELECT DurableId FROM EntityParticle WHERE DurableId IN :ids].size());
    }

    @IsTest
    static void domainParser() {
        System.Domain d = System.DomainParser.parse(URL.getOrgDomainUrl());
        System.assertEquals(null, d.getSandboxName());
        System.assertEquals(System.DomainType.ORG_MY_DOMAIN, d.getDomainType());
    }

    @IsTest
    static void jsonDatesAndChannels() {
        try {
            JSON.deserialize('"2026-13-45T99:99:99Z"', Datetime.class);
            System.assert(false);
        } catch (JSONException e) {
            System.assert(e.getMessage().startsWith('Cannot parse'));
        }
        try {
            JSON.deserialize('"2026-13-45"', Date.class);
            System.assert(false);
        } catch (JSONException e) {
            System.assert(e.getMessage().startsWith('Cannot parse'));
        }
        System.assertEquals('Email', QuickText.Channel.getDescribe().getPicklistValues()[0].getValue());
    }

    @IsTest
    static void metadataFieldLink() {
        Wide6CLink__mdt link = [SELECT Target__r.QualifiedApiName, Column__r.QualifiedApiName FROM Wide6CLink__mdt WHERE DeveloperName = 'Linked'];
        System.assertEquals('Name', link.Column__r.QualifiedApiName);
        List<String> ids = new List<String>{ Wide6CLink__mdt.getInstance('Linked').Column__c };
        System.assertEquals('Account.Name', [SELECT DurableId FROM EntityParticle WHERE DurableId IN :ids].DurableId);
        System.assert(!Wide6CLink__mdt.SObjectType.getDescribe().isSearchable());
        System.assertEquals('Wide6CLink__mdt', [SELECT Target__r.QualifiedApiName FROM Wide6CLink__mdt WHERE DeveloperName = 'Self'].Target__r.QualifiedApiName);
    }

    @IsTest
    static void numericBindList() {
        insert new Account(Name = 'a', NumberOfEmployees = 10);
        Map<String, Object> binds = new Map<String, Object>{ 'p0' => 10, 'p1' => 30 };
        System.assertEquals(1, Database.queryWithBinds('SELECT Id FROM Account WHERE NumberOfEmployees IN (:p0, :p1)', binds, AccessLevel.SYSTEM_MODE).size());
    }

    @IsTest
    static void siteApis() {
        Iterable<Id> ids = new List<Id>{ UserInfo.getUserId() };
        System.assertEquals(String.valueOf(UserInfo.getUserId()), String.join(ids, ','));
        System.assertEquals(0, new Auth.AuthConfiguration('', '').getSamlProviders().size());
        System.assert(Auth.AuthConfiguration.getAuthProviderSsoDomainUrl('https://x', '/', 'Dev').contains('Dev'));
        try {
            String s = null;
        } catch (Site.ExternalUserCreateException e) {
            System.assertEquals(0, e.getDisplayMessages().size());
        }
    }
}
