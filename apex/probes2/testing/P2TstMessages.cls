@IsTest
private class P2TstMessages {
    @IsTest
    static void check() {
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, 'bad'));
        Assert.isTrue(ApexPages.hasMessages(), 'ApexPages.hasMessages()');
        Assert.isTrue(ApexPages.hasMessages(ApexPages.Severity.ERROR), 'ApexPages.hasMessages(ApexPages.Severity.ERROR)');
        Assert.areEqual('bad', ApexPages.getMessages()[0].getSummary(), '\'bad\' ;; ApexPages.getMessages()[0].getSummary()');
    }
}
