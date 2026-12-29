-- Existing receipt type 4 is independent of private garage and air modes.
-- Run only through apply-public-parking-migration.sh against a stopped server
-- or disposable DB; the wrapper validates the old/new exact constraints.
ALTER TABLE vehicle_evac_receipts
  MODIFY COLUMN destination int(11) NOT NULL CHECK (destination IN (1,2,3,4)),
  DROP CONSTRAINT CONSTRAINT_3,
  ADD CONSTRAINT CONSTRAINT_3 CHECK (
    (destination=2 AND dimension>0 AND slot>=0 AND position_after='' AND rotation_after='') OR
    (destination IN (1,3) AND dimension=0 AND slot=-1 AND position_after<>'' AND rotation_after<>'') OR
    (destination=4 AND garage_id=0 AND dimension=0 AND slot=-1 AND position_after<>'' AND rotation_after<>'')
  );
