@IsTest
private class CoverageSyntaxFixTest {
    private enum PlatformCachePartitionType { ORGANIZATION, SESSION }

    private static String syntaxFixData(String input) { return input + '!'; }

    private class SyntaxFixHolder {
        public String syntaxFixValue(String input) { return input + '?'; }
        public String run() {
            String syntaxFixValue = syntaxFixValue('i');
            return syntaxFixValue;
        }
    }

    private static Object reassign(TriggerOperation op, Object coverageNameHost) {
        switch on op {
            when BEFORE_INSERT {
                coverageNameHost = 'changed';
            }
        }
        return coverageNameHost;
    }

    @IsTest
    static void localsKeepTheirSpelling() {
        String caught;
        try {
            throw new SObjectException('boom');
        } catch (System.SObjectException sobjectException) {
            caught = sobjectException.getMessage();
        }
        Assert.areEqual('boom', caught);
        try {
            throw new DmlException('dml');
        } catch (DMLException dmlException) {
            caught = dmlException.getMessage();
        }
        Assert.areEqual('dml', caught);
        Assert.areEqual('changed', (String) reassign(TriggerOperation.BEFORE_INSERT, 'x'));
    }

    @IsTest
    static void localNamedLikeMethod() {
        String syntaxFixData = syntaxFixData('s');
        Assert.areEqual('s!', syntaxFixData);
        Assert.areEqual('i?', new SyntaxFixHolder().run());
    }

    @IsTest
    static void keywordEnumMembers() {
        Assert.areEqual('FORMAT', CoverageSyntaxFixEnum.FORMAT.name());
        Assert.areEqual(CoverageSyntaxFixEnum.TOLABEL, CoverageSyntaxFixEnum.valueOf('TOLABEL'));
        Assert.areEqual(4, CoverageSyntaxFixEnum.values().size());
    }

    @IsTest
    static void enumHidesStandardObject() {
        PlatformCachePartitionType kind = PlatformCachePartitionType.SESSION;
        String picked;
        switch on kind {
            when ORGANIZATION { picked = 'org'; }
            when SESSION { picked = 'session'; }
        }
        Assert.areEqual('session', picked);
    }

    @IsTest
    static void flowTypeWithoutMetadata() {
        Type flowType = Flow.Interview.CoverageSyntaxFixMissingFlow.class;
        Assert.isTrue(flowType != null);
        Boolean failed = false;
        try {
            new Flow.Interview.CoverageSyntaxFixMissingFlow(new Map<String, Object>());
        } catch (TypeException e) {
            failed = true;
        }
        Assert.isTrue(failed);
    }
}
