@IsTest
private class P2LibUrlBad {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { new Url('not a url'); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: new Url(\'not a url\');'); }
    }
}
