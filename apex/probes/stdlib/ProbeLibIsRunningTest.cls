@IsTest
private class ProbeLibIsRunningTest {
    @IsTest
    static void check() {
        Assert.isTrue(Test.isRunningTest(), 'isTrue(Test.isRunningTest())');
    }
}
