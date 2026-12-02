document.querySelector('#send').onclick = () => {
  const row = document.createElement('div');row.className = 'ml';row.dataset.cid = crypto.randomUUID();row.dataset.at = Date.now();
  const author = document.createElement('b');author.textContent = document.querySelector('#name').value;author.dataset.u = author.textContent;
  const text = document.createElement('span');text.className = 'mtx';text.textContent = document.querySelector('#text').value;
  row.append(author,text);document.querySelector('.mlog').append(row);
};
document.querySelector('#system').onclick = () => { const row = document.createElement('div');row.className = 'ml mdiv';row.textContent = '시스템 알림';document.querySelector('.mlog').append(row); };
