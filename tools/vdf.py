import re
def parse(s):
 tokens=iter(re.findall(r'"((?:[^"\\]|\\.)*)"|([{}])',s))
 def block():
  pairs=[]
  for name,k in tokens:
   if k=='}':return pairs
   value,brace=next(tokens)
   pairs.append((name,block() if brace=='{' else value))
  return pairs
 return block()[0][1]
