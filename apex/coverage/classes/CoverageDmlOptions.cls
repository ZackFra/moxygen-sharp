public class CoverageDmlOptions {
    public static Account insertWithDefaultAssignmentRule(String name) {
        Account record = new Account(Name = name);
        Database.DMLOptions options = new Database.DMLOptions();
        options.assignmentRuleHeader.useDefaultRule = true;
        record.setOptions(options);
        insert record;
        return record;
    }

    public static Account insertWithOptions(String name) {
        Account record = new Account(Name = name);
        Database.DMLOptions options = new Database.DMLOptions();
        options.assignmentRuleHeader.useDefaultRule = true;
        options.optAllOrNone = true;
        Database.SaveResult result = Database.insert(record, options);
        if (!result.isSuccess()) {
            throw new DmlException('DMLOptions insert failed');
        }
        return record;
    }
}
