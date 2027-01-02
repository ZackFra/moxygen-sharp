@IsTest private class CoverageWide19CTest {
    static String t(Object x){ if(x==null) return 'null'; String k=(x instanceof Integer?'I':'')+(x instanceof Long?'L':'')+(x instanceof Decimal?'D':'')+(x instanceof Double?'F':''); return k+':'+String.valueOf(x)+':'+JSON.serialize(x); }

    @IsTest static void nq1r00() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.round()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:8:8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1r01() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.round(RoundingMode.HALF_UP)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:8:8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1r02() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.round(RoundingMode.DOWN)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:7:7', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1s08() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; f+=d; v=t(f); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:15.0:15.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1s36() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=1.50; v=t(x); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:1.50:1.50', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1c21() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t((Integer)(Object)l); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid conversion from runtime type Long to Integer', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1c24() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t((Integer)(Object)d); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid conversion from runtime type Decimal to Integer', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq1c28() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t((Long)(Object)f); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid conversion from runtime type Double to Long', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m97() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.min(g,e)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:7.0:7.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m115() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.ceil(-0.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:0:0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m116() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.floor(-0.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:-1:-1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m119() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.sqrt(-1)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Negative argument: -1.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m120() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.log(0)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:-Infinity:-Infinity', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m121() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.acos(2)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Invalid argument', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m132() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.abs((Integer)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m133() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.abs((Decimal)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m134() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.abs((Double)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m136() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round((Decimal)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m137() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.floor((Double)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m139() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.pow(null,2)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq2m140() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.exp(1000)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:Infinity:Infinity', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3d02() {
        String r;
        try { Object v='-'; v=t(Decimal.valueOf(' 5')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid decimal:  5', r);
    }

    @IsTest static void nq3d21() {
        String r;
        try { Object v='-'; v=t(Decimal.valueOf('5-')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid decimal: 5-', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3d34() {
        String r;
        try { Object v='-'; v=t(Decimal.valueOf('٥')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:5:5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3i02() {
        String r;
        try { Object v='-'; v=t(Integer.valueOf(' 5')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid integer:  5', r);
    }

    @IsTest static void nq3i09() {
        String r;
        try { Object v='-'; v=t(Integer.valueOf('5.')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:5:5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3i34() {
        String r;
        try { Object v='-'; v=t(Integer.valueOf('٥')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:5:5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3l09() {
        String r;
        try { Object v='-'; v=t(Long.valueOf('5.')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:5:5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3l34() {
        String r;
        try { Object v='-'; v=t(Long.valueOf('٥')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:5:5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v26() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Integer.valueOf((Decimal)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v27() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Integer.valueOf((Object)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v28() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Double.valueOf((Object)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v30() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Decimal.valueOf((Long)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v31() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Integer.valueOf((Object)true)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid integer: true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3v32() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Double.valueOf((Object)true)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid double: true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3x05() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=((Object)i).equals(l); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3x06() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=((Object)e).equals(i); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3x07() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=((Object)g).equals(e); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3x15() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=e.hashCode(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1075576832', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3x17() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=d.hashCode(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1075707904', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y15() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Double x=-2.5; v=t(x.round()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:-2:-2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y17() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=2.5; v=t(x.round(RoundingMode.UNNECESSARY)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Scale insufficient', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y18() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=2.5; v=t(x.round(null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y24() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Double x; v=t(x.round()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y57() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Long x=d.round(); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq3y60() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.round()+1)+t(d.round()/2)+t(d.round()*1.5); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:9:9LDF:4:4DF:12.0:12.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m01() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.sqrt(Decimal.valueOf(-2))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Negative argument: -2.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m04() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.asin(2)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Invalid argument', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m06() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.log(-1)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:NaN:NaN', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m13() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.ceil(2.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:3:3', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m14() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.floor(2.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:2:2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m26() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.max(g,e)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:7.0:7.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m30() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.max(g,Decimal.valueOf('7.00'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:7.0:7.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m34() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.min(Decimal.valueOf('7.0'),Decimal.valueOf('7.00'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:7.0:7.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m36() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.min(Decimal.valueOf('7.00'),Decimal.valueOf('7.0'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:7.00:7.00', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m42() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.signum(Double.valueOf('NaN'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:NaN:NaN', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m48() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round(Math.exp(1000))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Integer overflow: 9223372036854775807', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4m50() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round(Math.log(0))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Integer overflow: -9223372036854775808', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j01() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=JSON.serialize(new List<Double>{Math.exp(1000)}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=[Infinity]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j02() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=JSON.serialize(new Map<String,Object>{'a'=>Math.log(0)}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('={"a":-Infinity}', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j03() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=JSON.serializePretty(Math.exp(1000)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Infinity', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j13() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=(Decimal)Math.exp(1000); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Cannot represent Double \'Infinity\' as a Decimal', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j14() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=Decimal.valueOf(Math.exp(1000)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Cannot represent Double \'Infinity\' as a Decimal', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j15() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=Integer.valueOf(Math.exp(1000)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2147483647', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq4j18() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=Math.exp(1000)+d; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Cannot represent Double \'Infinity\' as a Decimal', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o09() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(100000*100000); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:1410065408:1410065408', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o18() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(b.longValue()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:7766279631452241920:7766279631452241920', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o19() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(b.round()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:7766279631452241920:7766279631452241920', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o27() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t((Integer)d); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-1294967296:-1294967296', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o28() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t((Integer)b); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:1661992960:1661992960', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o32() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t((Long)b); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:7766279631452241920:7766279631452241920', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o36() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Math.round(d)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-1294967295:-1294967295', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o37() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Math.roundToLong(b)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:7766279631452241920:7766279631452241920', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o38() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Math.round(f)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Integer overflow: 3000000000', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o39() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Math.round(k)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Integer overflow: 3000000000', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o40() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Integer.valueOf(d)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-1294967296:-1294967296', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o41() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Integer.valueOf(f)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:2147483647:2147483647', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5o42() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; v=t(Integer.valueOf(k)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-1294967296:-1294967296', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5p16() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; Integer x=Integer.valueOf(d); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=-1294967296', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5p17() {
        String r;
        try { Object v='-'; Integer i=2147483647; Integer n=-2147483647-1; Long l=9223372036854775807L; Long m=-9223372036854775807L-1; Decimal d=3000000000.7; Decimal b=Decimal.valueOf('1e20'); Double f=Double.valueOf('3e9'); Double h=Double.valueOf('1e20'); Long k=3000000000L; Integer x=Integer.valueOf(h); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2147483647', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q00() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Decimal.valueOf((Integer)null)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q06() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Integer.valueOf('-5.')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-5:-5', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q10() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Decimal.valueOf('1.5e2')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:1.5E+2:1.5E+2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q12() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Decimal.valueOf('-1.25E+4')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:-1.25E+4:-1.25E+4', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q25() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.floor(3)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:3.0:3.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q35() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.floor(i/2.0)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:3:3', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q36() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.ceil(i*1.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DF:11:11', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q51() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round(Double.valueOf('NaN'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:0:0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q57() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Integer.valueOf(Double.valueOf('NaN'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:0:0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q59() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Decimal.valueOf(Double.valueOf('NaN'))); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Cannot represent Double \'NaN\' as a Decimal', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q63() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round(2147483647.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:-2147483648:-2147483648', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q65() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.round(-2147483648.6)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ILDF:2147483647:2147483647', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q66() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(Math.roundToLong(9223372036854775807.5)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:-9223372036854775808:-9223372036854775808', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q69() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.setScale(0,RoundingMode.UNNECESSARY)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Scale insufficient', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q70() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.divide(3,0,RoundingMode.UNNECESSARY)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.MathException:Scale insufficient to represent division', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q71() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d?.round()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:8:8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5q77() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=t(d.round()/3); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=LDF:2:2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5e00() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=i.equals(l); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5e07() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=d.equals(f); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5e24() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=((Object)e).hashCode(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1075576832', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5e27() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=JSON.serializePretty(new List<Double>{Math.exp(1000),Double.valueOf('NaN')}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=[ Infinity, NaN ]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5e28() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; v=JSON.serialize(new List<Double>{Double.valueOf('NaN')},true); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=[NaN]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s01() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Long y; Decimal x=Decimal.valueOf(y); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s03() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Double y; Decimal x=Decimal.valueOf(y); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s07() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Object y; Object z=Integer.valueOf(y); v=z; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s08() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Object y; List<Object> z=new List<Object>(); z.add(Integer.valueOf(y)); v=z; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=(null)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s09() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Object y; v=JSON.serialize(Double.valueOf(y)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s11() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=1.50; x=2.500; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2.500', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s28() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=true?1.50:2.50; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1.50', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s32() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Map<String,Decimal> x=new Map<String,Decimal>{'a'=>1.50}; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('={a=1.50}', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s56() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=Math.max(d,10.50); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=10.50', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s58() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x; x=x??1.50; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1.50', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s84() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Long x=d?.round(); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s95() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=d?.round()??0.5; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=8', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s106() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=d.round()/3; v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s117() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; RoundingMode rm; v=t(d.round(rm)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s118() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; RoundingMode rm; v=t(d.setScale(0,rm)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s119() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; RoundingMode rm; v=t(d.divide(2,0,rm)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s120() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Double x; v=x.intValue(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument cannot be null.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s128() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=Math.floor(2.5); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s129() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Double x=Math.floor(2.5); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2.0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void nq5s133() {
        String r;
        try { Object v='-'; Integer i=7; Long l=7L; Decimal d=7.5; Decimal e=7; Double f=7.5; Double g=7; Decimal x=Math.ceil(i/2.0); v=x; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=4', r.replaceAll('\\s+',' ').trim());
    }

}
