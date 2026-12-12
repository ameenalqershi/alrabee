// Only split headings explicitly present as standalone lines in the backend's plain-text description.
const headings=['المهام والمسؤوليات','المتطلبات','المزايا'] as const;
export function splitDescription(description:string){
 const sections:Record<string,string[]>={'عن الوظيفة':[]};
 let current='عن الوظيفة';
 for(const line of description.split(/\r?\n/)){
  const label=line.trim().replace(/[:：]$/,'').trim();
  if(headings.some(h=>h===label)){current=label;sections[current]??=[];}
  else sections[current].push(line);
 }
 return {intro:sections['عن الوظيفة'].join('\n').trim(),sections:headings.flatMap(title=>{const text=sections[title]?.join('\n').trim();return text?[{title,text}]:[];})};
}
