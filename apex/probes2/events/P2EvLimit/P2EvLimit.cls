@IsTest
private class P2EvLimit {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'a'));
        Assert.areEqual(1, Limits.getPublishImmediateDML(), '1 ;; Limits.getPublishImmediateDML()');
        Assert.areEqual(150, Limits.getLimitPublishImmediateDML(), '150 ;; Limits.getLimitPublishImmediateDML()');
    }
}
