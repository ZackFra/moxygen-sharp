@IsTest
private class ProbeLibPageReference {
    @IsTest
    static void check() {
        PageReference p = new PageReference('/apex/foo?x=1');
        Assert.areEqual('1', p.getParameters().get('x'), 'areEqual(\'1\', p.getParameters().get(\'x\'))');
    }
}
