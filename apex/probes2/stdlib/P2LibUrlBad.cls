@IsTest
private class P2LibUrlBad {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { new Url('not a url'); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: new Url(\'not a url\');'); }
    }
}
