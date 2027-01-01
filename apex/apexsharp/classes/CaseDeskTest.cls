@IsTest
private class CaseDeskTest {
    @IsTest
    static void opensCases() {
        Case opened = CaseDesk.openCase('Printer');
        Case found = CaseDesk.find(opened.Id);
        Assert.areEqual('Printer', found.Subject, 'subject');
        Assert.areEqual('New', found.Status, 'status');
    }

    @IsTest
    static void closesCases() {
        Case opened = CaseDesk.openCase('Network');
        Case closed = CaseDesk.close(opened);
        Assert.areEqual('Closed', closed.Status, 'closed');
        Assert.areEqual(opened.Id, closed.Id, 'same case');
    }

    @IsTest
    static void readsStatusFromCaseVariable() {
        Case record = CaseDesk.openCase('Email');
        Case current = record;
        Assert.areEqual('New', CaseDesk.statusOf(current), 'status');
        Assert.areNotEqual(null, current.Id, 'id');
    }

    @IsTest
    static void missingCasesAreNull() {
        Assert.areEqual(null, CaseDesk.statusOf(null), 'null case');
    }
}
