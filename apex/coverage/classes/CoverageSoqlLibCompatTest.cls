@IsTest
private class CoverageSoqlLibCompatTest {
    private static String echo(String s) { return s; }

    @IsTest
    static void mapsFromGroupedRows() {
        insert new List<Account>{ new Account(Name = 'aa'), new Account(Name = 'bb') };
        List<AggregateResult> names = [SELECT Name Id, COUNT(Id) FROM Account GROUP BY Name];
        Assert.areEqual(2, new Map<String, SObject>(names).keySet().size());
        List<AggregateResult> owners = [SELECT OwnerId Id, COUNT(Id) FROM Account GROUP BY OwnerId];
        Assert.isTrue(new Map<Id, SObject>(owners).containsKey(UserInfo.getUserId()));
        String error;
        try { Security.stripInaccessible(AccessType.READABLE, owners); } catch (InvalidParameterValueException e) { error = e.getMessage(); }
        Assert.areEqual('AggregateResult SObject types are not supported', error);
    }

    @IsTest
    static void profileLicense() {
        Profile p = [SELECT UserType, UserLicense.MasterLabel FROM Profile WHERE Id = :UserInfo.getProfileId()];
        Assert.areEqual('Standard', p.UserType);
        Assert.areEqual('Salesforce', p.UserLicense.MasterLabel);
        Profile q = [SELECT Description FROM Profile WHERE Id = :UserInfo.getProfileId()];
        Assert.isTrue(q.isSet('Description'));
        Assert.isFalse(q.isSet('Name'));
        List<PermissionSet> limited = [SELECT Profile.Name FROM PermissionSet WHERE IsOwnedByProfile = true AND Profile.UserType = 'Standard'
            AND Id NOT IN (SELECT ParentId FROM ObjectPermissions WHERE SobjectType = 'Account' AND PermissionsRead = true)];
        Assert.isFalse(limited.isEmpty());
        for (PermissionSet ps : limited) Assert.areNotEqual('System Administrator', ps.Profile.Name);
    }

    @IsTest
    static void textForms() {
        Location l = Location.newInstance(0, 10);
        Assert.areEqual('0.0,10.0', '' + l.getLatitude() + ',' + l.getLongitude());
        Assert.areEqual('1.5', String.valueOf(Location.newInstance(1.50, 2).getLatitude()));
        Assert.areEqual('System.Location[getLatitude=0.0;getLongitude=10.0;]', String.valueOf(l));
        String prefix = '%';
        Assert.areEqual('%null%', prefix + echo(null) + '%');
        Assert.areEqual('%null', '%' + echo(null));
        Double lat = l.getLongitude();
        Assert.areEqual(10, lat);
        Assert.areEqual('10.0', '' + lat);
        Object boxed = lat;
        Boolean pick = true;
        Assert.areEqual('=10.0', '=' + (pick ? boxed : prefix));
        Assert.areEqual('10.0', String.valueOf(lat));
        Assert.areEqual('2.0', 'x' + Math.sqrt(4) == 'x2.0' ? String.valueOf(Math.sqrt(4)) : 'bad');
        Assert.areEqual('(10.0)', String.valueOf(new List<Double>{ lat }));
        Double big = 12345678;
        Assert.areEqual('1.2345678E7', '' + big);
    }
}
