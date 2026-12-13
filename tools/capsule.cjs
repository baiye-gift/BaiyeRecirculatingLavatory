// Draw independent game layers in the transparent chassis' 1024 x 1536 registration space.
const fs=require('node:fs'), path=require('node:path')
const {Resvg}=require('@resvg/resvg-js')
const out=path.resolve(__dirname,'../art/capsule-layers')
fs.mkdirSync(out,{recursive:true})
const ink='#231729', light='#affff6'
const line=(d,c,w)=>`<path d="${d}" stroke="${c}" stroke-width="${w}" fill="none" stroke-linecap="round"/>`
const dot=(x,y,r,c,s='none',w=0)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="${c}" stroke="${s}" stroke-width="${w}"/>`
const glass=[
 'M138 480 H481 L476 627 Q475 665 440 665 H173 Q139 665 139 631 Z',
 'M211 266 Q220 170 315 162 H432 Q446 235 515 233 Q585 230 597 161 H707 Q796 162 805 267 L763 255 L748 238 H716 Q694 238 696 282 Q692 333 724 334 H757 L767 330 Q748 352 706 352 H299 Q217 352 211 266 Z'
]
function save(name,body){
 const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1536" viewBox="0 0 1024 1536">
 <defs><linearGradient id="a" x2="0" y2="1"><stop stop-color="#15e6d5"/><stop offset="1" stop-color="#01a5b8"/></linearGradient>
 ${glass.map((d,i)=>`<clipPath id="c${i}"><path d="${d}"/></clipPath>`).join('')}
 <clipPath id="bowl"><ellipse cx="306" cy="1094" rx="125" ry="23"/></clipPath></defs>${body}</svg>`
 fs.writeFileSync(path.join(out,name+'.png'),new Resvg(svg,{font:{loadSystemFonts:false}}).render().asPng())
}
for(let kg=0;kg<=24;kg++){
 const top=kg>10
 const y=top?352-12*(kg-10):664-12*kg
 let art=''
 if(!top){
  // The float swings on a rigid arm around a fixed pin.
  const cy=Math.min(619,y-9), cx=392-Math.sqrt(166**2-(cy-510)**2)
  const arm=`M392 510 L${cx} ${cy}`
  art=line(arm,ink,20)+line(arm,'#bfbfca',11)+dot(392,510,19,'#a8a9b8',ink,6)+dot(392,510,6,ink)+dot(cx,cy,42,'#ee9516',ink,7)+dot(cx-2,cy-6,34,'#ffcc19')+dot(cx-13,cy-19,10,'#fff9c8')
 }
 if(kg){
  let wave=`M100 ${y}`
  for(let x=100;x<840;x+=92)wave+=' q23 -7 46 0 t46 0'
  art+=`<path d="${wave}V700H100Z" fill="url(#a)" opacity=".83"/>`+line(wave,light,6)
  for(const [x,dy,r] of (top?[[329,23,11],[602,48,8],[632,68,13],[309,90,7]]:[[176,34,8],[371,21,10],[406,80,6],[329,77,13]])){
   if(y+dy+r<(top?350:661))art+=dot(x,y+dy,r,'none','#81fbea',3)+dot(x-3,y+dy-3,3,'white')
  }
  art+=line(top?'M248 211q-24 72 12 104':'M163 500v137 M459 501v135','#fcffff50',13)
 }
 save('water_'+String(kg).padStart(2,'0'),`<g clip-path="url(#c${+top})">${art}</g>`)
}
save('reserve_mark_10',line('M137 544h39',ink,10)+line('M137 544h39','#ffdc68',5)+line('M141 604h20','#efffff',4))
// Each layer follows the chassis coordinates. One phase per 16 native frames.
const gold='#ffdf82', dirty='#afbf38'
const pipe=(p)=>line(p,ink,35)+line(p,'#477582',24)+line(p,'#99cacf',12)
const drain='M393 1250Q507 1250 507 1156V1042Q507 995 561 995H600'
const feed='M226 1410H92Q56 1410 56 1368V731Q56 679 143 644'
const outlet='M902 778H974'
save('plumbing',pipe(drain)+pipe(feed)+pipe(outlet)+[[974,778],[226,1410],[393,1250],[591,995]].map(([x,y])=>dot(x,y,22,'#cb9058',ink,6)+dot(x,y,12,'#45717c',ink,4)).join(''))
const flow=(p,t,color,shine)=>line(p,color,21)+
 '<path d="'+p+'" fill="none" stroke="'+shine+'" stroke-width="12" stroke-linecap="round" stroke-dasharray="39 57" stroke-dashoffset="'+(-96*t)+'"/>'
const tank='M605 1003Q700 1026 784 1003V1112Q690 1142 605 1112Z'
for(let n=0;n<=5;n++){
 let s='<path d="'+tank+'" fill="#244452" stroke="#412836" stroke-width="5"/>'
 if(n){
  let h=1098-13*n
  s+='<path d="M609 '+h+'q42 -10 82 0t89 0V1106Q690 1133 609 1106Z" fill="#df9130"/>'
  s+=line('M612 '+h+'q44 -10 81 0t82 0',gold,8)
  for(let j=0;j<12*n;j++)s+=dot(618+(j*47)%154,h+8+(j*19)%(n*12),3+j%3,j%3?'#ffd669':'#a76128')
 }
 s+=line('M626 1022v75','#ffffff77',13)+line('M767 1020v76','#c0ffff66',5)
 save('sand'+n,s)
}
const returnPipe='M829 1302Q904 1290 904 1190V567Q904 469 837 423Q796 401 796 325Q796 284 747 284'
const pumpIn='M694 1176V1192Q694 1221 651 1221H624Q587 1221 587 1262V1294'
for(let i=0;i<16;i++){
 const f=i/16,t=f*Math.PI*2
 save('intake_'+i,flow(feed,f,'#0498c8',light))
 save('exhaust_'+i,flow(outlet,f,'#0076a4',light))
 let s=flow(drain,f,'#788327','#eeff72')+flow('M695 858V924',f,'#87962a','#eff778')
 for(let j=0;j<7;j++){
  const a=(f+j/7)%1
  s+=dot(636+j*21+6*Math.sin(t+j),1020+a*83,5+j%4,a<.5?dirty:'#2ae1d7',a<.5?gold:light,3)
 }
 s+=line('M616 1105Q690 1129 774 1105','#27e1de',12)
 save('filtration_'+i,s)
 let p=dot(725,1302,61,'#163044',ink,8)+dot(725,1302,52,'#145766','#e9a75b',6)
 for(let j=0;j<3;j++){
  let a=t+j*2*Math.PI/3
  p+=line('M'+(725+16*Math.cos(a))+' '+(1302+16*Math.sin(a))+'Q'+(725+41*Math.cos(a))+' '+(1302+41*Math.sin(a))+' '+(725+38*Math.cos(a+.63))+' '+(1302+38*Math.sin(a+.63)),j?'#6fe1de':gold,16)
 }
 save('rotor_'+i,flow(pumpIn,f,'#00a1b1',light)+p+dot(725,1302,12,'#f4d582',ink,4))
 save('recycle_'+i,flow(returnPipe,f,'#008eaa',light)+line('M880 646h50M880 1076h50',ink,31)+line('M880 646h50M880 1076h50','#a49283',20))
 let wash=flow('M701 641V711',f,'#00c3e0','#f3ffff')+line('M665 717q35 -10 75 0',light,8)
 for(let j=0;j<4;j++){
  const a=(2*f+j/4)%1
  for(const sign of [-1,1])wash+=dot(701+sign*(12+a*57),711-37*Math.sin(a*Math.PI),9-a*5,'#5bffff')
 }
 save('washjet_'+i,wash)
 let flush='<g clip-path="url(#bowl)">'+dot(304,1098,150,'#0ebac7')
 for(let j=0;j<3;j++){
  const a=t+j*2.094
  flush+=line(`M${305+108*Math.cos(a)} ${1094+17*Math.sin(a)} Q${305+100*Math.cos(a+.7)} ${1094+16*Math.sin(a+.7)} ${305+44*Math.cos(a+1.6)} ${1094+8*Math.sin(a+1.6)}`,light,8)
 }
 save('swirl_'+i,flush+'</g>'+flow('M306 666V704',f,'#00a8c0',light))
}
save('step',line('M565 1164H815',ink,42)+line('M565 1164H815','#bc8b5c',29)+line('M563 1155H815','#ffe4b7',9)+line('M577 1168H606M774 1168H803','#493545',9))


// Separate foreground panel, drawn in chassis coordinates in front of the user.
const shell='M47 1418V804Q48 708 146 704L403 702Q521 708 525 830L525 1418Z'
const panel=(d,fill,w=10)=>'<path d="'+d+'" fill="'+fill+'" stroke="'+ink+'" stroke-linejoin="round" stroke-width="'+w+'"/>'
let door=panel(shell,'#bf907b',14)+panel('M53 1393V802Q55 716 144 711H405Q509 718 511 826V1393Z','#fff2df',6)
door+=panel('M79 1368V827Q79 742 157 742H391Q486 742 486 834V1368Z','#ddc3b4',9)
door+=panel('M84 1325V823Q86 755 159 753H393Q475 754 478 831V1326Q299 1382 84 1325Z','#f7e5d9',4)
door+=line('M107 992V842Q107 781 170 779H265','#fffaf2',18)
door+=panel('M76 1043Q279 1091 490 1043V1153Q298 1202 76 1153Z','#237880',10)
door+=line('M93 1062Q282 1103 474 1062','#52ded0',10)
door+=dot(287,1114,76,'#be8b63',ink,10)+dot(287,1109,63,'#ffce55',ink,6)+dot(287,1108,50,'#e25a36',ink,5)
door+=line('M269 1107V1090a18 18 0 1 1 36 0v17',ink,13)+line('M269 1107V1090a18 18 0 1 1 36 0v17','#fff4db',7)
door+='<rect x="254" y="1101" width="66" height="44" rx="9" fill="#fff1cd" stroke="#231729" stroke-width="6"/>'+dot(287,1120,7,ink)
for(let i=0;i<3;i++){door+=line('M177 '+(845+i*37)+'h208','#fff9e8',23)+line('M177 '+(839+i*37)+'h208',ink,20)+line('M178 '+(843+i*37)+'h206','#746269',9)}
for(let x of [107,458])door+=dot(x,1349,12,'#b69d9b',ink,4)+line('M'+(x-5)+' 1353l10 -9',ink,3)
save('privacy',door)


// Telescopic panels retract into the permanent sill. The top edge of each
// raised panel carries the next one. Only exposed portions are drawn.
const sill=panel('M39 1403Q40 1387 63 1387H504Q530 1387 532 1405V1432H39Z','#b78769',9)
 +line('M64 1398H509','#ffe1bb',10)+line('M105 1419H468',ink,9)
save('sill',sill)
const ease=x=>{x=Math.max(0,Math.min(1,x));return x*x*(3-2*x)}
const sections=[[1210,1400],[963,1210],[689,963]]
for(let i=0;i<16;i++){
 let fx=''
 for(let j=0;j<3;j++){
  const [top,bottom]=sections[j],progress=ease((i-5*j)/5)
  if(!progress)continue
  const lift=(bottom-top)*(1-progress)
  const slot='slot'+j
  let face=door
  if(i<15)face=face.replace('#e25a36','#74cfc0').replace('M269 1107V1090a18 18 0 1 1 36 0v17','M269 1107V1090a18 18 0 1 1 36 0v-4')
  fx+='<clipPath id="'+slot+'"><rect width="560" y="'+(top+lift)+'" height="'+(bottom-top-lift)+'"/></clipPath>'+
      '<g clip-path="url(#'+slot+')"><g transform="translate(0 '+lift+')">'+face+
      (j===2?'':line('M54 '+(top+6)+'H518',ink,12)+line('M69 '+(top+17)+'H501','#fffbec',8))+'</g></g>'
 }
 save('shutter_'+i,fx+sill)
}
