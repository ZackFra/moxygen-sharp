@IsTest
private class P2AsyOptsDup {
    @IsTest
    static void check() {
        AsyncOptions o = new AsyncOptions();
        o.DuplicateSignature = QueueableDuplicateSignature.Builder().addId(UserInfo.getUserId()).addString('s').addInteger(1).build();
        System.enqueueJob(new Q(), o);
        { Boolean thrown_ = false; try { System.enqueueJob(new Q(), o); } catch (DuplicateMessageException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected DuplicateMessageException: System.enqueueJob(new Q(), o);'); }
    }
}
