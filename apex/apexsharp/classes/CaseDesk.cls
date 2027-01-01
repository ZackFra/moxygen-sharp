public class CaseDesk {
    public static Case openCase(String subject) {
        Case record = new Case(Subject = subject, Status = 'New');
        insert record;
        return record;
    }

    public static Case find(Id caseId) {
        List<Case> rows = [SELECT Id, Subject, Status FROM Case WHERE Id = :caseId];
        return rows.isEmpty() ? null : rows[0];
    }

    public static Case close(Case record) {
        Case updated = record;
        updated.Status = 'Closed';
        update updated;
        return find(updated.Id);
    }

    public static String statusOf(Case record) {
        Case current = record;
        return current == null ? null : current.Status;
    }
}
