"""Dependency-aware qualification: failures never imply success or suppress independent probes."""
class AttemptRunner:
    def __init__(self, summary, save):
        self.rows = summary.setdefault('attempts', {})
        self.save = save

    def execute(self, name, action, depends=()):
        if name in self.rows:
            raise RuntimeError('Duplicate qualification attempt: '+name)
        blocked = [d for d in depends if self.rows.get(d, {}).get('status') != 'PASS']
        if blocked:
            self.rows[name] = {'status':'BLOCKED','dependencies':blocked}
        else:
            try:
                action()
                self.rows[name] = {'status':'PASS'}
            except Exception as exc:
                self.rows[name] = {'status':'FAIL','error':str(exc)}
        self.save()
        print(self.rows[name]['status'],name,self.rows[name].get('error',''),flush=True)
        return self.rows[name]['status'] == 'PASS'

    def require_success(self):
        failed = [name for name,row in self.rows.items() if row['status'] != 'PASS']
        if failed:
            raise RuntimeError('Qualification failed or blocked: '+', '.join(failed))
