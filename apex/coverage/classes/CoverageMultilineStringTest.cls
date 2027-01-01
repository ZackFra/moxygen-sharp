@IsTest
private class CoverageMultilineStringTest {
    @IsTest
    static void multilineStrings() {
        String a = '''
            one  
              two 'q' "d"

            ''';
        Assert.areEqual('one\n  two \'q\' "d"\n\n', a);
        String b = '''
            one
          ''';
        Assert.areEqual('  one\n', b);
        String c = '''
            one\
            two''';
        Assert.areEqual('onetwo', c);
        insert new CoveragePrefix__c(Name = 'x');
        String q = '''
            SELECT Id
            FROM CoveragePrefix__c
            WHERE Name = 'x'
            ''';
        Assert.areEqual(1, Database.query(q).size());
    }
}
