@IsTest
private class ProbeSynSwitchEnum {
    @IsTest
    static void check() {
        Color c = Color.RED;
        Integer r = 0;
        switch on c {
            when RED { r = 1; }
            when GREEN { r = 2; }
        }
        Assert.areEqual(1, r, 'areEqual(1, r)');
    }

    enum Color { RED, GREEN }
}
