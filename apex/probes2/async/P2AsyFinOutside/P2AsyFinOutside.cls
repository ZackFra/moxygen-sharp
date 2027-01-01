@IsTest
private class P2AsyFinOutside {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { System.attachFinalizer(new F()); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: System.attachFinalizer(new F());'); }
    }

    class F implements Finalizer { public void execute(FinalizerContext c) { } }
}
