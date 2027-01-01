@IsTest
private class P2TstPage {
    @IsTest
    static void check() {
        PageReference pr = new PageReference('/apex/x?a=1');
        pr.getParameters().put('b', '2');
        Test.setCurrentPage(pr);
        Assert.areEqual('1', ApexPages.currentPage().getParameters().get('a'), '\'1\' ;; ApexPages.currentPage().getParameters().get(\'a\')');
        Assert.areEqual('2', ApexPages.currentPage().getParameters().get('b'), '\'2\' ;; ApexPages.currentPage().getParameters().get(\'b\')');
    }
}
