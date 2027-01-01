@IsTest
private class ProbeSchemaChildRels {
    @IsTest
    static void check() {
        Boolean found = false;
        for (Schema.ChildRelationship cr : Account.SObjectType.getDescribe().getChildRelationships()) {
            if (cr.getRelationshipName() == 'Contacts') { found = true; }
        }
        Assert.isTrue(found, 'isTrue(found)');
    }
}
