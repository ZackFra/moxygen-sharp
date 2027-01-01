@IsTest
private class P2AsyOptsDup {
    @IsTest
    static void check() {
        AsyncOptions o = new AsyncOptions();
        o.DuplicateSignature = QueueableDuplicateSignature.Builder().addId(UserInfo.getUserId()).addString('s').addInteger(1).build();
        System.enqueueJob(new Q(), o);
        { Boolean thrownFlag = false; try { System.enqueueJob(new Q(), o); } catch (DuplicateMessageException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DuplicateMessageException: System.enqueueJob(new Q(), o);'); }
    }
}
