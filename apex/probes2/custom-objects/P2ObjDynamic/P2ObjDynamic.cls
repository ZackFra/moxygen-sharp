@IsTest
private class P2ObjDynamic {
    @IsTest
    static void check() {
        SObject o = Schema.getGlobalDescribe().get('Widget__c').newSObject();
        o.put('Name', 'dyn');
        o.put('Qty__c', 5);
        insert o;
        Assert.areEqual('dyn', Database.query('SELECT Name FROM Widget__c')[0].get('Name'), '\'dyn\' ;; Database.query(\'SELECT Name FROM Widget__c\')[0].get(\'Name\')');
        Assert.areEqual(Widget__c.SObjectType, o.Id.getSObjectType(), 'Widget__c.SObjectType ;; o.Id.getSObjectType()');
    }
}
