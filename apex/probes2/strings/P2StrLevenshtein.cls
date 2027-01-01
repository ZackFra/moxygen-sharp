@IsTest
private class P2StrLevenshtein {
    @IsTest
    static void check() {
        Assert.areEqual(3, 'kitten'.getLevenshteinDistance('sitting'), '3 ;; \'kitten\'.getLevenshteinDistance(\'sitting\')');
    }
}
