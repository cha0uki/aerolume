# Prints the MSL source embedded in Shaders.cs (between the raw-string delimiters).
import sys
s = open(sys.argv[1]).read()
a = s.index('"""\n') + 4
b = s.rindex('\n""";')
print(s[a:b])
