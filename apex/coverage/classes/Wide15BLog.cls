public class Wide15BLog {
    public class StopException extends Exception {}
    public static String mode;
    public static void run() {
        if (mode == 'rec' && Trigger.isInsert) insert new Wide15B__c(Name = 'r');
        if (mode == 'und' && Trigger.isUndelete) throw new StopException('stop');
    }
}
