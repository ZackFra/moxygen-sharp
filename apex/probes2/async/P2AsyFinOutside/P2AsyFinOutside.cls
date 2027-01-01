@IsTest
private class P2AsyFinOutside {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { System.attachFinalizer(new F()); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: System.attachFinalizer(new F());'); }
    }

    class F implements Finalizer { public void execute(FinalizerContext c) { } }
}
