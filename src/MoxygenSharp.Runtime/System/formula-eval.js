var fe = (function () {
  var I = moxygenSformulaInternals
  var C = I.context
  var T = Object.assign({}, I.types)
  var BN = C.ROUND(1, 0).constructor.clone({ DECIMAL_PLACES: 60, EXPONENTIAL_AT: [-1e9, 1e9] })
  var F = {}
  var NUM = /^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$/
  var NAMES = { number: 'Number', string: 'Text', boolean: 'Boolean', date: 'Date', datetime: 'Date/Time', time: 'Time', picklist: 'Picklist', multipicklist: 'Picklist', blob: 'BlobValue', geo: 'Location' }
  var MISSING = '__MISSING LABEL__ PropertyFile - val null not found in section FormulaFieldExceptionDataTypes'
  var EMPTY = '\u0001fe-empty'
  var ADDABLE = 'Number, Date, Date/Time'

  function fail(m) { var e = new Error('fe'); e.fe = m; throw e }
  function handled(m) { throw new Error('fe-handled:' + m) }
  function fatal(m) { throw new Error('fe-fatal:' + m) }
  function bad(kind, name, want, got) { fail("Incorrect parameter type for " + kind + " '" + name + "'. Expected " + want + ', received ' + (NAMES[got] || got)) }
  function badArg(name) { fail("Incorrect argument type for function '" + name + "()'. ") }
  function misused(node, names) {
    var p = path(node)
    var n = p ? p[p.length - 1] : ''
    if (names && names[n]) n = names[n]
    fail('Field ' + n + ' is a picklist field. Picklist fields are only supported in certain functions. <a href="javascript:openPopupFocusEscapePounds(\'https://help.salesforce.com/apex/htdoor?loc=help&target=tips_on_building_formulas.htm%23picklists_and_msps&section=Customizing&language=en_US&release=264.15.11&instance=USA1044\', \'Help\', 700, 600, \'width=700,height=600,resizable=yes,toolbar=yes,status=no,scrollbars=yes,menubar=yes,directories=no,location=no,dependant=no\', false, false);">Tell me more</a>')
  }
  function path(n) {
    if (!n) return null
    if (n.type === 'Identifier') return [n.name]
    if (n.type === 'MemberExpression') return path(n.object).concat([n.property.name])
    return null
  }

  // Numbers carry their scale, as Java BigDecimal values do.
  function sc(v) { return v == null ? 0 : (v.feScale != null ? v.feScale : Math.max(0, BN(v).dp() || 0)) }
  function num(v, s) { var b = BN(v); b.feScale = Math.max(0, s); return b }
  function rawScale(t) {
    var m = /(?:\.(\d*))?(?:[eE]([+-]?\d+))?$/.exec(t)
    return Math.max(0, (m[1] ? m[1].length : 0) - (m[2] ? +m[2] : 0))
  }
  function lit(t) { return num(t, rawScale(t)) }
  function dbl(x) {
    if (!isFinite(x)) fatal('Invalid number')
    var t = String(x)
    return num(t, Math.max(1, rawScale(t)))
  }
  function plain(v) { return BN(v).toFixed() }
  function fixed(v, max) {
    var b = BN(v), s = sc(v)
    if (max != null && s > max) {
      var room = Math.max(0, Math.min(max, max - Math.max(0, (b.e == null ? 0 : b.e) + 1)))
      if (s > room) { b = b.dp(room, 4); s = room }
    }
    return b.toFixed(s)
  }
  function two(f) { return function (a, b) { return a == null || b == null ? null : f(BN(a), BN(b), sc(a), sc(b)) } }
  function one(f) { return function (a) { return a == null ? null : f(BN(a), sc(a)) } }
  function places(d) { return BN(d).integerValue(1).toNumber() }
  function round(v, s, d, mode) {
    var p = places(d)
    if (p >= s) return num(v, s)
    if (p >= 0) return num(v.dp(p, mode), p)
    return num(v.shiftedBy(p).integerValue(mode).shiftedBy(-p), 0)
  }
  F['$$ADD_NUMBER$$'] = two(function (a, b, x, y) { return num(a.plus(b), Math.max(x, y)) })
  F['$$SUBTRACT_NUMBER$$'] = two(function (a, b, x, y) { return num(a.minus(b), Math.max(x, y)) })
  F['$$MULTIPLY_NUMBER$$'] = two(function (a, b, x, y) { return num(a.times(b), x + y) })
  F['$$DIVIDE_NUMBER$$'] = two(function (a, b, x, y) {
    if (b.isZero()) throw new Error('moxygen-division-by-zero')
    var q = a.div(b), want = Math.max(0, x - y)
    if (q.dp() < 40) return num(q, Math.max(want, q.dp()))
    var r = q.precision(39, 4)
    return num(r, 39 - (r.e + 1))
  })
  F['$$POWER_NUMBER$$'] = two(function (a, b, x) {
    if (!b.isInteger()) fatal('Invalid exponent')
    return num(a.pow(b), x * Math.max(0, b.toNumber()))
  })
  F['$$MINUS_NUMBER$$'] = one(function (a, s) { return num(a.negated(), s) })
  F['$$PLUS_NUMBER$$'] = function (a) { return a }
  F.ABS = one(function (a, s) { return num(a.abs(), s) })
  F.ROUND = two(function (a, d, s) { return round(a, s, d, 4) })
  F.TRUNC = two(function (a, d, s) { return round(a, s, d, 1) })
  F.MOD = two(function (a, b, x, y) {
    if (b.isZero()) throw new Error('moxygen-division-by-zero')
    return num(a.mod(b), Math.max(x, y))
  })
  function pickN(sign) {
    return function () {
      var best = null
      if (!arguments.length) fatal('No arguments')
      for (var i = 0; i < arguments.length; i++) {
        var v = arguments[i]
        if (v == null) return null
        if (best == null || BN(v).comparedTo(best) !== -sign) best = v
      }
      return best
    }
  }
  F.MAX = pickN(1)
  F.MIN = pickN(-1)
  F.VALUE = function (s) {
    if (s == null || s === '') return null
    if (!NUM.test(s)) fatal('Invalid number')
    return lit(s)
  }
  F.ISNUMBER = function (s) { return s != null && NUM.test(s) }
  F.PI = function () { return lit('3.14159265358979323846') }
  var M = { SQRT: Math.sqrt, EXP: Math.exp, LN: Math.log, LOG: function (x) { return Math.log(x) / Math.LN10 }, SIN: Math.sin, COS: Math.cos, TAN: Math.tan, ASIN: Math.asin, ACOS: Math.acos, ATAN: Math.atan }
  Object.keys(M).forEach(function (k) { F[k] = one(function (a) { return dbl(M[k](a.toNumber())) }) })
  F.ATAN2 = two(function (a, b) { return dbl(Math.atan2(a.toNumber(), b.toNumber())) })

  // Text
  function isWord(c) { return /[0-9]/.test(c) || c.toLowerCase() !== c.toUpperCase() }
  F.BR = function () { return ' ' }
  F.INITCAP = function (s) {
    if (s == null || s === '') return null
    var out = '', prev = false
    for (var i = 0; i < s.length; i++) {
      var c = s.charAt(i)
      out += prev ? c.toLowerCase() : c.toUpperCase()
      prev = isWord(c)
    }
    return out
  }
  F.CHR = function (n) {
    if (n == null) return null
    var c = places(n)
    return c <= 0 || c > 65535 ? null : String.fromCharCode(c)
  }
  F.ASCII = function (s) { return s == null || s === '' ? null : num(s.charCodeAt(0), 0) }
  F.HYPERLINK = function (u, t, g) { return '_HL_ENCODED_' + (u || ' ') + '_HL_' + (t || ' ') + '_HL_' + (g == null ? '_blank' : g) + '_HL_' }
  F.IMAGE = function (u, t, h, w) {
    var r = '_IM1_' + (u || ' ') + '_IM2_' + (t || ' ') + '_IM3_'
    return arguments.length > 2 ? r + '_' + plain(h || 0) + '_IM4_' + plain(w || 0) + '_IM5_' : r
  }
  F.$text = function (v) { return v == null ? null : plain(v) }
  ;[['<', function (a, b) { return a < b }], ['>', function (a, b) { return a > b }], ['<=', function (a, b) { return a <= b }], ['>=', function (a, b) { return a >= b }]].forEach(function (o) {
    F['$cmp' + o[0]] = function (a, b) { return a == null || b == null || a === '' || b === '' ? null : o[1](String(a), String(b)) }
  })

  // Dates
  function p2(n) { return (n < 10 ? '0' : '') + n }
  function p3(n) { return ('00' + n).slice(-3) }
  function ms(s) {
    var m = /^(-?\d+)-(\d\d)-(\d\d)(?:T(\d\d):(\d\d):(\d\d)(?:\.(\d+))?)?/.exec(s)
    var d = new Date(0)
    d.setUTCFullYear(+m[1], +m[2] - 1, +m[3])
    d.setUTCHours(+(m[4] || 0), +(m[5] || 0), +(m[6] || 0), m[7] ? +((m[7] + '00').slice(0, 3)) : 0)
    return d.getTime()
  }
  function iso(t) { return new Date(t).toISOString().replace('Z', '+0000') }
  function valid(y, mo, d) { var t = new Date(Date.UTC(y, mo - 1, d)); return t.getUTCFullYear() === y && t.getUTCMonth() === mo - 1 && t.getUTCDate() === d }
  function year(s) { if (!/^\d{4}(?:-|$)/.test(s)) handled('Invalid year for DATEVALUE function') }
  function unparsable(s) { handled('java.text.ParseException: Unparseable date: "' + s + '"') }
  F.$datevalue = function (s) {
    if (s == null || s === '') return null
    year(s)
    var m = /^(\d{4})-(\d+)-(\d+)/.exec(s)
    if (!m || !valid(+m[1], +m[2], +m[3])) unparsable(s)
    return m[1] + '-' + p2(+m[2]) + '-' + p2(+m[3])
  }
  F.$datetimevalue = function (s) {
    if (s == null || s === '') return null
    year(s)
    var m = /^(\d{4})-(\d+)-(\d+) (\d+):(\d+):(\d+)/.exec(s)
    if (!m || !valid(+m[1], +m[2], +m[3]) || +m[4] > 23 || +m[5] > 59 || +m[6] > 59) unparsable(s)
    return iso(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]))
  }
  F.$timevalue = function (s) {
    if (s == null || s === '') return null
    var m = /^(\d{1,2}):(\d{1,2}):(\d{1,2})\.(\d{1,3})$/.exec(s)
    if (!m || +m[1] > 23 || +m[2] > 59 || +m[3] > 59) handled('Invalid time format: ' + s)
    return p2(+m[1]) + ':' + p2(+m[2]) + ':' + p2(+m[3]) + '.' + p3(+m[4]) + 'Z'
  }
  F.DATE = function (y, m, d) {
    if (y == null || m == null || d == null) return null
    var r = C.DATE(y, m, d)
    if (r == null) fatal('Invalid date')
    return r
  }
  F.UNIXTIMESTAMP = function (s) { return s == null ? null : num(Math.floor(ms(s) / 1000), 0) }
  F.FROMUNIXTIME = function (n) { return n == null ? null : iso(Math.round(BN(n).toNumber() * 1000)) }
  F.$addmonths = function (s, n) {
    if (s == null || n == null) return null
    var t = iso(ms(s))
    return C.ADDMONTHS(t.substring(0, 10), n) + t.substring(10)
  }
  F.$lit = lit
  F.$field = function (v, shift) {
    if (v == null) return null
    return shift ? num(BN(v).shiftedBy(-2), Math.max(0, BN(v).shiftedBy(-2).dp())) : num(v, 1)
  }
  F.$or = function (v, d) { return v == null ? d : v }
  F.$zero = function (v) { return v == null ? num(0, 0) : v }

  function sig(args, ret) { return { type: 'function', arguments: args.map(function (a) { return { argument: { type: a }, optional: false } }), returns: { type: ret } } }
  T.BR = sig([], 'string')
  T.PI = sig([], 'number')
  T.INITCAP = sig(['string'], 'string')
  T.CHR = sig(['number'], 'string')
  T.ASCII = sig(['string'], 'number')
  T.TRUNC = sig(['number', 'number'], 'number')
  T.UNIXTIMESTAMP = sig(['any'], 'number')
  T.FROMUNIXTIME = sig(['number'], 'datetime')
  T.ATAN2 = sig(['number', 'number'], 'number')
  T.ADDMONTHS = sig(['any', 'number'], 'date')
  ;['SIN', 'COS', 'TAN', 'ASIN', 'ACOS', 'ATAN'].forEach(function (k) { T[k] = sig(['number'], 'number') })
  ;['AND', 'OR', 'MAX', 'MIN'].forEach(function (k) { T[k] = { type: 'function', arguments: T[k].arguments.map(function (a) { return { argument: a.argument, optional: true } }), returns: T[k].returns } })
  function many(a, ret) { var o = []; for (var i = 0; i < 50; i++) o.push({ argument: { type: a }, optional: true }); return { type: 'function', arguments: o, returns: { type: ret } } }
  function str(f, blank) { return function (s) { return s == null || s === '' ? (blank === undefined ? null : blank) : f(String(s)) } }
  function html(s) { return s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;') }
  function js(s, keep) { return s.replace(keep ? /[\\'"\n\r\t]/g : /[\\'"<>\n\r\t]/g, function (c) { return { '<': '\\u003C', '>': '\\u003E', '\n': '\\n', '\r': '\\r', '\t': '\\t' }[c] || '\\' + c }) }
  function def(name, args, ret, impl) { T[name] = args.type ? args : sig(args, ret); F[name] = impl }
  def('REVERSE', ['string'], 'string', str(function (s) { return s.split('').reverse().join('') }))
  def('LENGTH', ['string'], 'number', function (s) { return num(s == null ? 0 : String(s).length, 0) })
  def('UUID', [], 'string', function () { return moxygenUuid() })
  def('URLENCODE', ['string'], 'string', str(function (s) { return encodeURIComponent(s).replace(/%20/g, '+').replace(/[!'()~]/g, function (c) { return '%' + c.charCodeAt(0).toString(16).toUpperCase() }) }, EMPTY))
  def('HTMLENCODE', ['string'], 'string', str(html))
  def('JSENCODE', ['string'], 'string', str(js))
  def('JSINHTMLENCODE', ['string'], 'string', str(function (s) { return html(js(s, true)) }))
  def('CONCAT', many('any', 'string'), null, function () {
    if (!arguments.length) return EMPTY
    var out = ''
    for (var i = 0; i < arguments.length; i++) {
      var v = arguments[i]
      if (v == null || v === '') return null
      out += typeof v === 'string' ? v : fixed(v)
    }
    return out
  })
  def('ISBLANK', ['any'], 'boolean', function (v) { return v == null || v === '' })
  def('NOT', ['boolean'], 'boolean', function (v) { return v == null ? null : !v })
  def('POWER', ['number', 'number'], 'number', two(function (a, b) { return dbl(Math.pow(a.toNumber(), b.toNumber())) }))
  def('PERCENTAGE', ['number', 'number'], 'number', function (a, b) {
    if (a == null || b == null) fatal('Missing argument')
    return num(BN(a).times(b).shiftedBy(-2).dp(16, 4), 16)
  })
  function total(a) { var t = num(0, 0); for (var i = 0; i < a.length; i++) if (a[i] != null) t = F['$$ADD_NUMBER$$'](t, a[i]); return t }
  def('SUM', many('number', 'number'), null, function () { return total(arguments) })
  def('AVG', many('number', 'number'), null, function () { return arguments.length ? F['$$DIVIDE_NUMBER$$'](total(arguments), num(arguments.length, 0)) : num(0, 0) })
  def('DATEDIFF', ['any', 'any'], 'number', function (a, b) { return a == null || b == null ? null : num(Math.round((ms(b) - ms(a)) / 864e5), 0) })
  def('AGE', ['any'], 'number', function (a) {
    if (a == null) return null
    var t = moxygenLocalDate(Date.now()).split('-'), d = a.split('-')
    var y = t[0] - d[0]
    if (t[1] + t[2] < d[1] + d[2]) y--
    return num(Math.max(0, y), 0)
  })
  def('LIKE', ['string', 'string'], 'boolean', function (p, s) {
    if (p == null || s == null || p === '' || s === '') return false
    var re = String(p).replace(/[.*+?^${}()|[\]\\]/g, '\\$&').replace(/%/g, '[\\s\\S]*').replace(/_/g, '[\\s\\S]')
    return new RegExp('^' + re + '$').test(s)
  })
  F.REGEX = function (s, p) { var r = moxygenFeRegex(s == null ? '' : String(s), p == null ? '' : String(p)); if (r < 0) fatal('Invalid pattern'); return r > 0 }
  def('FORMATCURRENCY', ['string', 'number'], 'string', function (c, n) {
    if (c == null || n == null) return null
    var d = /^(JPY|KRW|VND|CLP|ISK|UGX|XAF|XOF|XPF|PYG|RWF)$/.test(c) ? 0 : /^(BHD|KWD|OMR|JOD|TND|IQD|LYD)$/.test(c) ? 3 : 2
    return c + ' ' + BN(n).toFormat(d, 4)
  })
  def('GEOLOCATION', ['number', 'number'], 'geo', function (a, b) { return a == null || b == null ? null : [BN(a).toNumber() * Math.PI / 180, BN(b).toNumber() * Math.PI / 180] })
  def('DISTANCE', ['geo', 'geo', 'string'], 'number', function (a, b, u) {
    if (a == null || b == null) return null
    var x = Math.sin((b[0] - a[0]) / 2), y = Math.sin((b[1] - a[1]) / 2)
    var h = x * x + Math.cos(a[0]) * Math.cos(b[0]) * y * y
    return dbl(2 * Math.asin(Math.sqrt(h)) * (u === 'km' ? 6371.009 : 3958.761))
  })
  def('BASE64DECODE', ['string'], 'blob', str(function (s) { return moxygenBase64(s) }))
  def('BASE64ENCODE', ['blob'], 'string', function (b) { return b })
  def('HASH', ['string', 'blob'], 'blob', function (a, b) { if (a == null || b == null) return null; var h = moxygenHash(a, b); if (!h) fatal('Invalid hash'); return h })
  def('SIGN', ['string', 'blob', 'blob'], 'blob', function () { fatal('SIGN is not available') })
  def('TOSTRING', ['any'], 'string', function () { return null })
  def('GETSESSIONID', [], 'string', function () { return 'NULL_SESSION_ID' })
  def('URLFOR', ['any', 'any'], 'string', function (a) { return a })
  def('LINKTO', ['any', 'any'], 'string', function (a, b) { return '<a href="' + b + '">' + a + '</a>' })
  ;[['ISNEW', [], 'boolean'], ['ISCLONE', [], 'boolean'], ['ISCHANGED', ['any'], 'boolean'], ['PRIORVALUE', ['any'], 'any'], ['NUMBER', [], 'number'], ['CURRENCYRATE', ['string'], 'number']].forEach(function (d) {
    def(d[0], d[1], d[2], function () { fatal(d[0] + ' is not available') })
  })
  ;['NUMBER', 'DATE', 'DATETIME', 'TIME'].forEach(function (k) {
    ;['LT', 'GT', 'LTE', 'GTE', 'EQ', 'NEQ'].forEach(function (o) {
      var n = '$$' + o + '_' + k + '$$'
      F[n] = function (a, b) { return a == null || b == null ? null : C[n](a, b) }
    })
  })

  function call(name, args) { return { type: 'CallExpression', callee: { type: 'Identifier', name: name }, arguments: args, optional: false } }
  function L(v) { return { type: 'Literal', value: v } }
  function R(e, t) { return { e: e, t: t } }
  function norm(t) { return t === 'id' || t === 'html' ? 'string' : t === 'currency' || t === 'percent' ? 'number' : t }
  function isPick(t) { return t === 'picklist' || t === 'multipicklist' }

  function compile(src, types, zero, want, template, names) {
    var ast
    src = src.replace(/"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, function (q) { return q.replace(/\\(.)/g, function (all, c) { return c === 'n' ? '\n' : c === 't' ? '\t' : c === 'r' ? '\r' : all }) })
    moxygenFeParsing = true
    try { ast = I.parse(src) } catch (err) { fail(syntax(src)) } finally { moxygenFeParsing = false }

    function field(node, t, keep) {
      var k = t.type
      if (k === 'id') { var id = R(call('$$CASEUNSAFEID$$', [node]), 'string'); id.id = t.feId || 'Id'; return id }
      if (k === 'number' || k === 'currency' || k === 'percent') {
        var e = call('$field', [node, L(k === 'percent')])
        return R(zero && !keep ? call('$zero', [e]) : e, 'number')
      }
      if (k === 'string') return R(call('$or', [node, L('')]), 'string')
      if (k === 'boolean') return R(call('$or', [node, L(false)]), 'boolean')
      return R(node, k)
    }
    function walk(n, keep, allowPick) {
      var r = inner(n, keep)
      if (isPick(r.t) && !allowPick) misused(n, names)
      return r
    }
    function inner(n, keep) {
      switch (n.type) {
        case 'Literal':
          if (typeof n.value === 'number') return R(call('$lit', [L(n.raw)]), 'number')
          if (typeof n.value === 'string') return R(n, 'string')
          if (typeof n.value === 'boolean') return R(n, 'boolean')
          return R(n, 'any')
        case 'Identifier':
          if (!Object.prototype.hasOwnProperty.call(types, n.name)) fail('Could not access the following field: ' + n.name + '. Contact your administrator.')
          return field(n, types[n.name], keep)
        case 'MemberExpression':
          var p = path(n), t = { type: 'object', properties: types }
          for (var i = 0; i < p.length; i++) {
            var next = t.type === 'object' && Object.prototype.hasOwnProperty.call(t.properties, p[i]) ? t.properties[p[i]] : null
            if (!next || (i < p.length - 1 && next.type !== 'object')) {
              if (i === 0 && p[0].charAt(0) === '$') fail('Field ' + p.join('.') + ' does not exist. Check spelling.')
              if (i < p.length - 1) fail('Field ' + p[i] + ' does not exist. Check spelling.')
              fail('Could not access the following field: ' + p[i] + '. Contact your administrator.')
            }
            t = next
          }
          return field(n, t, keep)
        case 'UnaryExpression':
          var a = walk(n.argument)
          if (n.operator === '!') {
            if (a.t !== 'boolean' && a.t !== 'any') bad('function', 'not()', 'Boolean', a.t)
            return R(call('NOT', [a.e]), 'boolean')
          }
          if (a.t !== 'number' && a.t !== 'any') bad('operator', n.operator, 'Number', a.t)
          return R(call(n.operator === '-' ? '$$MINUS_NUMBER$$' : '$$PLUS_NUMBER$$', [a.e]), 'number')
        case 'LogicalExpression':
          var fn = n.operator === '&&' ? 'AND' : 'OR'
          var sides = [walk(n.left), walk(n.right)]
          sides.forEach(function (s) { if (s.t !== 'boolean' && s.t !== 'any') bad('function', fn.toLowerCase() + '()', 'Boolean', s.t) })
          return R(call('$' + fn, [sides[0].e, sides[1].e]), 'boolean')
        case 'BinaryExpression': return binary(n)
        case 'CallExpression': return fnCall(n)
      }
      fail('Syntax error')
    }
    var OPS = { '+': 'ADD', '-': 'SUBTRACT', '*': 'MULTIPLY', '/': 'DIVIDE', '**': 'POWER', '<': 'LT', '>': 'GT', '<=': 'LTE', '>=': 'GTE', '===': 'EQ', '!==': 'NEQ' }
    function binary(n) {
      var l = walk(n.left), r = walk(n.right)
      var op = { '==': '===', '!=': '!==' }[n.operator] || n.operator
      var shown = { '===': '=', '!==': '<>', '**': '^' }[op] || op
      var lt = l.t, rt = r.t
      function no(w, g) { bad('operator', shown, w, g) }
      function out(name, t) { return R(call('$$' + name + '$$', [l.e, r.e]), t) }
      var args = [l.e, r.e]
      if (op === '&') {
        if (lt !== 'string' && lt !== 'any') no('Text', lt)
        if (rt !== 'string' && rt !== 'any') no('Text', rt)
        return out('CONCAT_STRING', 'string')
      }
      if (op === '*' || op === '/' || op === '**') {
        if (lt !== 'number' && lt !== 'any') no('Number', lt)
        if (rt !== 'number' && rt !== 'any') no('Number', rt)
        return out(OPS[op] + '_NUMBER', 'number')
      }
      var kind = lt === 'any' ? rt : lt
      if (op === '+' || op === '-') {
        if (op === '+' && lt === 'string') {
          if (rt !== 'string' && rt !== 'any') no('Text', rt)
          return out('CONCAT_STRING', 'string')
        }
        if (['number', 'date', 'datetime', 'time', 'any'].indexOf(lt) < 0) no(ADDABLE, lt)
        if (kind === 'any' || kind === 'number') {
          if (rt !== 'number' && rt !== 'any') no(ADDABLE, rt)
          return out(OPS[op] + '_NUMBER', 'number')
        }
        var K = kind.toUpperCase()
        if (rt === 'number' || rt === 'any') return out(OPS[op] + '_' + K, kind)
        if (op === '-' && rt === kind) return out('DIFF_' + K, 'number')
        no(ADDABLE, rt)
      }
      var eq = op === '===' || op === '!=='
      if (!eq && lt === 'boolean') no(ADDABLE, lt)
      if (lt !== 'any' && rt !== 'any' && lt !== rt) no(NAMES[lt], rt)
      if (kind === 'any') return R(L(null), 'boolean')
      if (kind === 'string' && !eq) return R(call('$cmp' + op, args), 'boolean')
      if (kind === 'boolean' && !eq) no(ADDABLE, rt)
      return out(OPS[op] + '_' + kind.toUpperCase(), 'boolean')
    }
    function fnCall(n) {
      var name = n.callee.name.toUpperCase()
      var t = name.charAt(0) !== '$' && Object.prototype.hasOwnProperty.call(T, name) ? T[name] : null
      var count = n.arguments.length
      var spec = t ? (Array.isArray(t.arguments) ? t.arguments : t.arguments(count)) : null
      var args = []
      for (var i = 0; i < count; i++) {
        var allow = i === 0 && ['TEXT', 'ISPICKVAL', 'INCLUDES', 'CASE'].indexOf(name) >= 0
        args.push(walk(n.arguments[i], name === 'ISBLANK' || name === 'ISNULL', allow))
      }
      if (!t) fail('Unknown function ' + n.callee.name + '. Check spelling.')
      var min = spec.filter(function (a) { return !a.optional }).length
      if (count < min || count > spec.length) fail("Incorrect number of parameters for function '" + name + "()'. Expected " + (count < min ? min : spec.length) + ', received ' + count)
      var es = args.map(function (a) { return a.e })
      var a0 = count ? args[0].t : null
      if (name === 'TEXT') {
        if (a0 === 'number') return R(call('$text', es), 'string')
        if (['date', 'datetime', 'time', 'picklist', 'any'].indexOf(a0) < 0) bad('function', 'TEXT()', 'Number, Date, Date/Time, Picklist', args[0].id || a0)
        return R(call('TEXT', [{ type: 'ArrayExpression', elements: [es[0], L(a0)] }]), 'string')
      }
      if (name === 'DATEVALUE') {
        if (a0 === 'string' || a0 === 'any') return R(call('$datevalue', es), 'date')
        if (a0 !== 'date' && a0 !== 'datetime') badArg(name)
        return R(call(name, es), 'date')
      }
      if (name === 'DATETIMEVALUE') {
        if (a0 === 'string' || a0 === 'any') return R(call('$datetimevalue', es), 'datetime')
        if (a0 !== 'date' && a0 !== 'datetime') badArg(name)
        return R(call(name, es), 'datetime')
      }
      if (name === 'TIMEVALUE') {
        if (a0 === 'string' || a0 === 'any') return R(call('$timevalue', es), 'time')
        if (a0 !== 'time' && a0 !== 'datetime') badArg(name)
        return R(call(name, es), 'time')
      }
      if (name === 'UNIXTIMESTAMP') {
        if (a0 !== 'date' && a0 !== 'datetime') badArg(name)
        return R(call(name, es), 'number')
      }
      if (name === 'ADDMONTHS' && a0 === 'datetime') {
        if (args[1].t !== 'number' && args[1].t !== 'any') bad('function', name + '()', 'Number', args[1].t)
        return R(call('$addmonths', es), 'datetime')
      }
      if (name === 'ADDMONTHS' && a0 !== 'date' && a0 !== 'any') bad('function', name + '()', 'Date', a0)
      if (name === 'CONCAT') args.forEach(function (a) { if (a.t !== 'string' && a.t !== 'number') bad('function', 'CONCAT()', 'Text', MISSING) })
      if (name === 'LENGTH' && a0 !== 'string' && a0 !== 'any') bad('function', 'LENGTH()', 'Text', MISSING)
      if (name === 'TOSTRING') bad('function', 'TOSTRING()', 'Apex Object', a0)
      if ((name === 'DATEDIFF' || name === 'AGE') && args.some(function (a) { return a.t !== 'date' })) badArg(name)
      if (name === 'DISTANCE' && n.arguments[2].type === 'Literal' && ['mi', 'km'].indexOf(n.arguments[2].value) < 0) fail("Incorrect parameter value for function 'DISTANCE()'. Expected 'mi'/'km', received \"" + n.arguments[2].value + '\"')
      var tpl = {}
      for (var j = 0; j < count; j++) {
        var w = spec[j].argument, g = args[j].t
        if (w.type === 'template') {
          var have = tpl[w.ref]
          if (have && have !== 'any') {
            if (g !== 'any' && g !== have && !(isPick(have) && g === 'string')) bad('function', name + '()', NAMES[have], g)
          } else {
            if (w.anyOf && g !== 'any') {
              var opts = w.anyOf.map(function (o) { return norm(o.type) })
              if (opts.indexOf(g) < 0) bad('function', name + '()', NAMES[opts[0]], g)
            }
            tpl[w.ref] = g
          }
        } else {
          var e = norm(w.type)
          if (e !== 'any' && g !== 'any' && e !== g) bad('function', name + '()', name === 'UPPER' || name === 'LOWER' ? '' : NAMES[e], g)
        }
      }
      var ret = t.returns.type === 'template' ? (tpl[t.returns.ref] || 'any') : norm(t.returns.type)
      if (name === 'CASE' && ret === 'boolean') badArg(name)
      var impl = name === 'CASE' && a0 === 'picklist' ? '$$MOXYGEN_PICKLIST_CASE$$' : name === 'AND' || name === 'OR' ? '$' + name : name
      return R(call(impl, es), ret)
    }
    var root = walk(ast, false, !template)
    var type = isPick(root.t) ? 'string' : root.t
    if (type === 'blob' || type === 'geo') fail('$result:' + NAMES[type])
    if (want && type !== 'any' && type !== want && !(type === 'datetime' && want === 'date')) fail('$result:' + type)
    var built = I.build(root.e)
    return {
      type: type,
      fields: I.fields(ast),
      evaluate: function (ctx) {
        var v = built.evaluate(Object.assign({}, ctx, C, F))
        if (v === undefined || v === null) return null
        if (type === 'number') {
          return { n: fixed(v, 28), full: fixed(v) }
        }
        if (type === 'string') return v === EMPTY ? '' : v === '' ? null : String(v)
        if (type === 'boolean') return !!v
        if (type === 'datetime') return iso(ms(v))
        return v
      }
    }
  }

  function tokens(s) {
    var re = /\s+|\/\*[\s\S]*?\*\/|("(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')|(\d+(?:\.\d+)?|\.\d+)|([A-Za-z_$][\w$]*)|(&&|\|\||==|<>|!=|<=|>=|[-+*\/^&=<>!(),.])|(["'])|([\s\S])/g
    var out = [], m
    while ((m = re.exec(s))) {
      if (m[1] || m[2]) out.push({ k: 'v', s: m[0] })
      else if (m[3]) out.push({ k: 'i', s: m[0] })
      else if (m[4]) out.push({ k: 'o', s: m[0] })
      else if (m[5] || m[6]) out.push({ k: 'x', s: m[0] })
    }
    return out
  }
  function syntax(s) {
    var ts = tokens(s), i = 0
    var BIN = ['||', '&&', '==', '=', '<>', '!=', '<=', '>=', '<', '>', '+', '-', '&', '*', '/', '^']
    function peek() { return ts[i] }
    function is(o) { return ts[i] && ts[i].k === 'o' && ts[i].s === o }
    function found() { var t = ts[i]; throw { m: t && t.k === 'x' ? 'Syntax error' : "Syntax error. Found '" + (t ? t.s : 'end of formula') + "'" } }
    function close() {
      if (is(')')) { i++; return }
      if (ts[i] && ts[i].k === 'x') found()
      throw { m: "Syntax error. Missing ')'" }
    }
    function expr() {
      unary()
      while (ts[i] && ts[i].k === 'o' && BIN.indexOf(ts[i].s) >= 0) { i++; unary() }
    }
    function unary() {
      var t = peek()
      if (!t) found()
      if (is('-') || is('+') || is('!')) { i++; return unary() }
      if (is('(')) { i++; expr(); return close() }
      if (t.k === 'v') { i++; return }
      if (t.k !== 'i') found()
      i++
      if (is('(')) {
        i++
        if (!is(')')) { expr(); while (is(',')) { i++; expr() } }
        return close()
      }
      while (is('.')) { i++; if (!ts[i] || ts[i].k !== 'i') found(); i++ }
    }
    for (var q = 0; q < ts.length; q++) if (ts[q].k === 'x') return 'Syntax error'
    try {
      expr()
      if (ts[i]) return ts[i].k === 'x' ? 'Syntax error' : "Syntax error. Extra '" + ts[i].s + "'"
      return 'Syntax error'
    } catch (e) { return e.m || 'Syntax error' }
  }
  return { compile: compile }
})()
moxygenLazy.$AND = function (arg, n) { for (var i = 0; i < n; i++) if (!arg(i)) return false; return true }
moxygenLazy.$OR = function (arg, n) { for (var i = 0; i < n; i++) if (arg(i)) return true; return false }
var feCache = {}
var feCount = 0
function feGet(req) {
  var key = JSON.stringify([req.formula, req.inputTypes, req.blankAsZero, req.returnType, req.template])
  var c = feCache[key]
  if (!c) {
    c = fe.compile(req.formula, req.inputTypes || {}, !!req.blankAsZero, req.returnType, !!req.template, req.names)
    if (++feCount > 256) { feCache = {}; feCount = 1 }
    feCache[key] = c
  }
  return c
}
function feCompile(payload) {
  try {
    var c = feGet(JSON.parse(payload))
    return JSON.stringify({ ok: true, type: c.type, fields: c.fields })
  } catch (err) { return JSON.stringify({ ok: false, error: err.fe || null, detail: String(err && err.message) }) }
}
function feEvaluate(payload) {
  var req = JSON.parse(payload)
  try {
    var c = feGet(req)
    moxygenStrict = true
    moxygenClock = req.clock || null
    return JSON.stringify({ ok: true, value: c.evaluate(req.context || {}) })
  } catch (err) { return JSON.stringify({ ok: false, error: String(err && err.message ? err.message : err) }) }
  finally { moxygenStrict = false }
}
