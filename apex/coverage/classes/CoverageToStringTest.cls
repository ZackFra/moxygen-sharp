@IsTest
private class CoverageToStringTest {
    @IsTest static void collectionsAndRecords() {
        Assert.areEqual('(a, {})', new List<Object>{ 'a', new Map<String, Object>() }.toString());
        Assert.areEqual('{a=true}', new Map<String, Object>{ 'a' => true }.toString());
        Assert.areEqual('{true}', new Set<Boolean>{ true }.toString());
        Assert.areEqual('Account:{Name=x}', new Account(Name = 'x').toString());
    }
    @IsTest static void blankId() {
        Account a = new Account();
        a.put('Id', '');
        Assert.isTrue(String.isBlank(a?.Id));
    }
    @IsTest static void orderAndLimit() {
        Assert.areEqual('{null=0, a=1, b=2}', String.valueOf(new Map<String, Integer>{ 'b' => 2, 'a' => 1, null => 0 }));
        Assert.areEqual('{9, 10}', String.valueOf(new Set<Integer>{ 10, 9 }));
        List<Integer> l = new List<Integer>();
        for (Integer i = 0; i < 12; i++) l.add(i);
        Assert.areEqual('(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, ...)', String.valueOf(l));
    }
    static String split(String s) { return s; }
    @IsTest static void splitBesideUserMethod() {
        String s = split('aba');
        Assert.areEqual('["a","b","a"]', JSON.serialize(s.split('')));
        Assert.areEqual('["a","b"]', JSON.serialize('a,b,,'.split(',')));
    }
}
