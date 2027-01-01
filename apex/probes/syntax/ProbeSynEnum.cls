@IsTest
private class ProbeSynEnum {
    @IsTest
    static void check() {
        Color c = Color.GREEN;
        Assert.areEqual('GREEN', c.name(), 'areEqual(\'GREEN\', c.name())');
        Assert.areEqual(1, c.ordinal(), 'areEqual(1, c.ordinal())');
        Assert.areEqual(3, Color.values().size(), 'areEqual(3, Color.values().size())');
        Assert.areEqual(Color.RED, Color.valueOf('RED'), 'areEqual(Color.RED, Color.valueOf(\'RED\'))');
    }

    enum Color { RED, GREEN, BLUE }
}
