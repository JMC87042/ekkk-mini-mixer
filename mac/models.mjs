import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {Readable,Transform} from 'node:stream';
import {pipeline} from 'node:stream/promises';
export async function hashFile(file) {const hash=crypto.createHash('sha256');for await(const b of fs.createReadStream(file))hash.update(b);return hash.digest('hex');}
export function targetPath(root,relative) {const target=path.resolve(root,relative);if(!target.startsWith(path.resolve(root)+path.sep))throw Error('Invalid model path');return target;}
export async function installModels(root,manifest,progress,request=fetch) {
 fs.mkdirSync(root,{recursive:true});let i=0;
 for(const f of manifest.files) {
  const target=targetPath(root,f.path);fs.mkdirSync(path.dirname(target),{recursive:true});i++;
  progress(`${i}/${manifest.files.length} · ${f.path}`);
  if(fs.existsSync(target)&&fs.statSync(target).size===f.size&&await hashFile(target)===f.sha256)continue;
  const response=await request(`https://huggingface.co/${manifest.repository}/resolve/${manifest.revision}/${f.path}`,{signal:AbortSignal.timeout(1200000)});
  if(!response.ok||!response.body)throw Error('모델 다운로드 실패. 인터넷 연결을 확인하세요.');
  let size=0;const limit=new Transform({transform(chunk,encoding,done){size+=chunk.length;if(size>f.size)done(Error('모델 크기가 다릅니다.'));else done(null,chunk);}});
  try {await pipeline(Readable.fromWeb(response.body),limit,fs.createWriteStream(target+'.part'));if(size!==f.size||await hashFile(target+'.part')!==f.sha256)throw Error('음성 모델 SHA256 검증 실패');fs.renameSync(target+'.part',target);}catch(e){fs.rmSync(target+'.part',{force:true});throw e;}
 }
 fs.writeFileSync(path.join(root,'verified.json'),manifest.revision);progress('설치 완료 · 남성 5 / 여성 5');
}
