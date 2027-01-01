public class CoverageAsyncFlagStore {
    public static String snapshot() {
        return String.valueOf(System.isBatch()) + ',' +
            String.valueOf(System.isFuture()) + ',' +
            String.valueOf(System.isQueueable()) + ',' +
            String.valueOf(System.isScheduled());
    }

    public static void record(String label) {
        Task row = new Task();
        row.Subject = label;
        row.Status = 'Completed';
        row.put('Description', snapshot());
        insert row;
    }

    public static String recorded(String label) {
        List<Task> rows = [SELECT Id, Subject, Description FROM Task WHERE Subject = :label];
        System.assertEquals(1, rows.size(), 'one snapshot for ' + label);
        Task row = rows[0];
        return (String) row.get('Description');
    }
}
