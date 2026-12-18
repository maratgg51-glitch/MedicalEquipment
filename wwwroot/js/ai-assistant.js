(function(){'use strict';
const panel=document.getElementById('aiAssistantPanel');if(!panel)return;
const backdrop=document.getElementById('aiAssistantBackdrop'),toggle=document.getElementById('aiAssistantToggle'),close=document.getElementById('aiAssistantClose'),newChat=document.getElementById('aiNewChat'),form=document.getElementById('aiChatForm'),input=document.getElementById('aiChatInput'),messages=document.getElementById('aiChatMessages'),send=document.getElementById('aiSendButton'),statusText=document.getElementById('aiConnectionText'),dot=document.getElementById('aiConnectionDot');
const key='medicalEquipmentAiChat';let history=[];let busy=false;
try{history=JSON.parse(localStorage.getItem(key)||'[]');if(!Array.isArray(history))history=[];}catch(_){history=[];}
function open(){panel.classList.add('is-open');backdrop.hidden=false;requestAnimationFrame(()=>backdrop.classList.add('is-visible'));panel.setAttribute('aria-hidden','false');document.body.style.overflow='hidden';input.focus();checkStatus();}
function shut(){panel.classList.remove('is-open');backdrop.classList.remove('is-visible');panel.setAttribute('aria-hidden','true');document.body.style.overflow='';setTimeout(()=>{if(!panel.classList.contains('is-open'))backdrop.hidden=true;},280);}
toggle.addEventListener('click',()=>{if(panel.classList.contains('is-open'))shut();else open();});close.addEventListener('click',shut);backdrop.addEventListener('click',shut);document.addEventListener('keydown',e=>{if(e.key==='Escape'&&panel.classList.contains('is-open'))shut();});
function setStatus(ok,t){statusText.textContent=t;dot.classList.toggle('is-online',ok);dot.classList.toggle('is-offline',!ok);}
async function checkStatus(){try{const r=await fetch('/api/ai/status');const d=await r.json();setStatus(!!d.available,d.available?'Локальная модель подключена · '+(d.model||'Ollama'):'Локальная модель не запущена');}catch(_){setStatus(false,'Помощник временно недоступен');}}
function save(){try{localStorage.setItem(key,JSON.stringify(history.slice(-40)));}catch(_){}}
function add(role,text,error){const el=document.createElement('div');el.className='ai-message '+(role==='user'?'ai-message-user':'ai-message-assistant')+(error?' ai-message-error':'');el.textContent=text;messages.appendChild(el);messages.scrollTop=messages.scrollHeight;}
function welcome(){messages.innerHTML='<div class="ai-welcome"><div class="ai-welcome-icon">✦</div><h2>Чем могу помочь?</h2><p>Помогу искать записи в базе, проверять полноту карточек и готовить выгрузки.</p><div class="ai-suggestions"><button type="button" class="ai-suggestion" data-prompt="Как организовать учёт медицинского оборудования?"><span>▦</span> Организация учёта оборудования</button><button type="button" class="ai-suggestion" data-prompt="Какие документы следует хранить на медицинское оборудование?"><span>▤</span> Документы на оборудование</button><button type="button" class="ai-suggestion" data-prompt="Проверь полноту карточек оборудования и покажи замечания."><span>✓</span> Проверка карточек оборудования</button><button type="button" class="ai-suggestion" data-prompt="Найди оборудование с просроченным техническим обслуживанием."><span>◷</span> Просроченное ТО</button><button type="button" class="ai-suggestion" data-prompt="Сформируй Excel-отчёт по оборудованию."><span>⇩</span> Выгрузить оборудование в Excel</button></div></div>';}
function render(){messages.innerHTML='';if(!history.length){welcome();return;}history.forEach(m=>add(m.role,m.content));}
messages.addEventListener('click',e=>{const b=e.target.closest('[data-prompt]');if(b){input.value=b.dataset.prompt;input.focus();}});
async function runLocalAction(msg){
 const lower=msg.toLowerCase();
 if(/экспорт|выгруз|скачай|сформируй.*(excel|эксель|отч[её]т)/i.test(msg)){
  const type=/сотрудник|персонал|работник/i.test(lower)?'staff':/договор/i.test(lower)?'contracts':/журнал то|истори.*то|обслуживан/i.test(lower)?'maintenance':'equipment';
  history.push({role:'user',content:msg});add('user',msg);
  const note='Готовлю файл отчёта. Если загрузка не началась, повторите запрос.';
  history.push({role:'assistant',content:note});add('assistant',note);save();
  window.location.href='/api/ai/data/export?type='+encodeURIComponent(type);return true;
 }
 if(/проверь|проверка|соответств|нарушен|замечан/i.test(msg)&&/оборуд|карточ|закон|росздрав/i.test(lower)){
  history.push({role:'user',content:msg});add('user',msg);save();
  busy=true;send.disabled=true;
  try{const r=await fetch('/api/ai/data/compliance');const d=await r.json();if(!r.ok)throw new Error(d.error||'Не удалось выполнить проверку.');
   const lines=['Проверка заполненности карточек оборудования','Активных единиц: '+d.activeEquipmentCount,'Найдено замечаний: '+d.findingsCount,''];
   (d.findings||[]).forEach(f=>lines.push('• '+f.equipment+': '+f.issue));
   lines.push('',d.disclaimer);
   const answer=lines.join('\n');history.push({role:'assistant',content:answer});add('assistant',answer);save();
  }catch(e){add('assistant',e.message||'Ошибка проверки.',true);}
  finally{busy=false;send.disabled=false;}return true;
 }
 return false;
}
async function sendMessage(value){const msg=(value||'').trim();if(!msg||busy||msg.length>4000)return;if(messages.querySelector('.ai-welcome'))messages.innerHTML='';if(await runLocalAction(msg)){input.value='';input.style.height='42px';return;}history.push({role:'user',content:msg});add('user',msg);save();input.value='';input.style.height='42px';busy=true;send.disabled=true;const typing=document.createElement('div');typing.id='aiTyping';typing.className='ai-typing';typing.innerHTML='<i></i><i></i><i></i>';messages.appendChild(typing);messages.scrollTop=messages.scrollHeight;
try{const r=await fetch('/api/ai/chat',{method:'POST',headers:{'Content-Type':'application/json','Accept':'application/json'},body:JSON.stringify({message:msg})});const d=await r.json();document.getElementById('aiTyping')?.remove();if(!r.ok)throw new Error(d.error||'Не удалось получить ответ.');const reply=d.reply||'Модель вернула пустой ответ.';history.push({role:'assistant',content:reply});add('assistant',reply);save();}
catch(err){document.getElementById('aiTyping')?.remove();add('assistant',err.message||'Ошибка соединения с локальной моделью.',true);}
finally{busy=false;send.disabled=false;input.focus();}}
form.addEventListener('submit',e=>{e.preventDefault();sendMessage(input.value);});input.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();form.requestSubmit();}});input.addEventListener('input',()=>{input.style.height='42px';input.style.height=Math.min(input.scrollHeight,120)+'px';});
newChat.addEventListener('click',()=>{if(busy)return;history=[];save();render();input.focus();});render();checkStatus();
})();