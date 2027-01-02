public class CovW9Action implements Queueable {
    public static String who;
    public static String checkpoint;
    public void execute(QueueableContext c) { who = UserInfo.getLastName(); }
    @InvocableMethod
    public static void run(List<String> inputs) {
        for (String input : inputs) {
            insert new FlowLog__c(Name = 'w9' + input);
            if (input == 'fail') throw new IllegalArgumentException('fail');
            EventBus.TriggerContext.currentContext().setResumeCheckpoint(input);
            checkpoint = EventBus.TriggerContext.currentContext().getResumeCheckpoint();
        }
    }
}
