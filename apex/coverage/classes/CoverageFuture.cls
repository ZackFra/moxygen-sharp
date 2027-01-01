public class CoverageFuture {
    @future
    public static void renameAccount(String accountName) {
        List<Account> rows = [SELECT Id, Name FROM Account WHERE Name = :accountName];
        if (!rows.isEmpty()) {
            rows[0].Phone = 'Future';
            update rows[0];
        }
    }
}
