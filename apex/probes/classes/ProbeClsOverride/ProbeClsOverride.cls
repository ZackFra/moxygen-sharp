@IsTest
private class ProbeClsOverride {
    @IsTest
    static void check() {
        ProbeAnimal a = new ProbeDog();
        Assert.areEqual('woof', a.speak(), 'areEqual(\'woof\', a.speak())');
        Assert.areEqual('base', a.kind(), 'areEqual(\'base\', a.kind())');
    }
}
