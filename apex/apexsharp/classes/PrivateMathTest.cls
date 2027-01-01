@IsTest
private class PrivateMathTest {
    @IsTest
    private static void addsThroughPrivateMethod() {
        Assert.areEqual(5, PrimitiveMath.add(2, 3), 'private test method');
    }

    @IsTest
    private static void privateMethodsSeeCollections() {
        Assert.areEqual(3, CollectionBox.size(new List<String>{ 'a', 'b', 'c' }), 'size');
    }

    @IsTest
    private static void privateMethodsCanAssertInequality() {
        Assert.areNotEqual('A', ControlFlow.label('A'), 'label differs from code');
    }

    @IsTest
    private static void privateMethodsCanQuery() {
        RecordDesk.createAccount('Private');
        Assert.areEqual(1, RecordDesk.countByName('Private'), 'private query');
    }
}
